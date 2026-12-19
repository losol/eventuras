'use client';

import { useState } from 'react';
import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Loading } from '@eventuras/ratio-ui/core/Loading';
import { Panel } from '@eventuras/ratio-ui/core/Panel';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Checkbox, CheckBoxLabel } from '@eventuras/ratio-ui/forms';
import { Drawer } from '@eventuras/ratio-ui/layout/Drawer';
import { Stack } from '@eventuras/ratio-ui/layout/Stack';
import { useToast } from '@eventuras/ratio-ui/toast';

import type { InvoicePreviewDto, OrderDto } from '@/lib/eventuras-sdk';
import { showInvoiceFeedback } from '@/lib/invoice-feedback';
import { getPaymentMethodLabel } from '@/lib/paymentMethod';

import { defaultChoices, FieldChoices, fieldsToUpdate, needsReview } from './customerFieldChoices';
import { CustomerFieldReview } from './CustomerFieldReview';
import { directDelivery, directSummary, needsConfirmation } from './invoiceDelivery';
import {
  getDraftOrders,
  getInvoiceableOrders,
  previewInvoice,
  sendInvoice,
} from './invoicingActions';
import { verifyOrderAction } from '../../../orders/actions';

const logger = Logger.create({
  namespace: 'web:admin:invoicing',
  context: { component: 'InvoiceWizard' },
});

type Outcome = 'sent' | 'skipped' | 'failed';

/** Previewed orders: those that match go straight through, the rest wait for a choice. */
type Prepared = {
  matching: OrderDto[];
  toReview: OrderDto[];
  previews: Record<number, InvoicePreviewDto>;
};

const payerOf = (order: OrderDto) =>
  order.registration?.customerName ?? order.user?.name ?? `#${order.orderId}`;

export function InvoiceWizard({ eventId }: Readonly<{ eventId: number }>) {
  const t = useTranslations('admin.economy.invoicing');
  const locale = useLocale();
  const toast = useToast();

  const [isOpen, setIsOpen] = useState(false);
  const [orders, setOrders] = useState<OrderDto[] | null>(null);
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const [queue, setQueue] = useState<OrderDto[]>([]);
  const [index, setIndex] = useState(0);
  const [previews, setPreviews] = useState<Record<number, InvoicePreviewDto>>({});
  const [choices, setChoices] = useState<FieldChoices>({});
  const [checking, setChecking] = useState<{ done: number; total: number } | null>(null);
  const [busy, setBusy] = useState(false);
  const [outcomes, setOutcomes] = useState<Record<number, Outcome>>({});
  const [drafts, setDrafts] = useState<OrderDto[]>([]);
  const [draftSelected, setDraftSelected] = useState<Set<number>>(new Set());
  const [verifying, setVerifying] = useState<{ done: number; total: number } | null>(null);
  const [pending, setPending] = useState<Prepared | null>(null);
  const [sending, setSending] = useState<{ done: number; total: number } | null>(null);
  const [direct, setDirect] = useState(false);

  const current = queue[index];
  const preview = current ? previews[current.orderId!] : undefined;
  const step = (() => {
    if (orders === null) return 'loading';
    if (verifying) return 'verifying';
    if (drafts.length > 0) return 'drafts';
    if (checking) return 'checking';
    if (sending) return 'sending';
    if (pending) return 'confirm';
    if (queue.length === 0 && Object.keys(outcomes).length === 0) return 'select';
    return current ? 'review' : 'done';
  })();

  const open = async () => {
    setIsOpen(true);
    setOrders(null);
    setQueue([]);
    setIndex(0);
    setOutcomes({});
    setPreviews({});
    setPending(null);
    setDirect(false);
    const draftResult = await getDraftOrders(eventId);
    if (draftResult.success) {
      setDrafts(draftResult.data);
      setDraftSelected(new Set(draftResult.data.map(o => o.orderId!)));
    } else {
      toast.error(draftResult.error.message);
      setDrafts([]);
    }
    await loadOrders();
  };

  const loadOrders = async () => {
    const result = await getInvoiceableOrders(eventId);
    if (!result.success) {
      toast.error(result.error.message);
      setOrders([]);
      return;
    }
    setOrders(result.data);
    setSelected(new Set(result.data.map(o => o.orderId!)));
  };

  // Drafts first: verified ones join the orders to invoice.
  const verifyDrafts = async () => {
    const chosen = drafts.filter(o => draftSelected.has(o.orderId!));
    let failed = 0;
    setVerifying({ done: 0, total: chosen.length });
    for (const [i, order] of chosen.entries()) {
      const result = await verifyOrderAction(order.orderId!).catch(() => null);
      if (!result?.success) {
        logger.error({ orderId: order.orderId, error: result?.error }, 'Failed to verify order');
        failed++;
      }
      setVerifying({ done: i + 1, total: chosen.length });
    }
    if (failed > 0) toast.error(t('verifyFailed', { count: failed }));
    setOrders(null);
    setDrafts([]);
    setVerifying(null);
    await loadOrders();
  };

  const record = (order: OrderDto, outcome: Outcome) =>
    setOutcomes(o => ({ ...o, [order.orderId!]: outcome }));

  const deliver = async (order: OrderDto, fields: FieldChoices) => {
    const result = await sendInvoice(eventId, order.orderId!, fieldsToUpdate(fields));
    if (!result.success) {
      logger.error({ orderId: order.orderId, error: result.error }, 'Failed to send invoice');
      toast.error(t('sendFailed'));
      return 'failed' as const;
    }
    showInvoiceFeedback(toast, result.data, {
      sent: t('feedback.sent'),
      queued: t('feedback.queued'),
      sendFailed: t('feedback.sendFailed'),
    });
    return 'sent' as const;
  };

  // Preview every order first; nothing is sent until the admin has seen where it goes.
  const start = async () => {
    const chosen = (orders ?? []).filter(o => selected.has(o.orderId!));
    const prepared: Prepared = { matching: [], toReview: [], previews: {} };
    setChecking({ done: 0, total: chosen.length });

    for (const [i, order] of chosen.entries()) {
      const result = await previewInvoice(order.orderId!);
      if (!result.success) {
        toast.error(result.error.message);
        record(order, 'failed');
      } else {
        prepared.previews[order.orderId!] = result.data;
        (needsReview(result.data) ? prepared.toReview : prepared.matching).push(order);
      }
      setChecking({ done: i + 1, total: chosen.length });
    }

    const summary = directSummary([...prepared.matching, ...prepared.toReview], prepared.previews);
    setDirect(summary.count > 0);
    setChecking(null);
    if (needsConfirmation(summary)) setPending(prepared);
    else await proceed(prepared);
  };

  const back = () => {
    setPending(null);
    setOutcomes({});
  };

  const proceed = async ({ matching, toReview, previews: found }: Prepared) => {
    setPending(null);
    setSending({ done: 0, total: matching.length });
    for (const [i, order] of matching.entries()) {
      record(order, await deliver(order, defaultChoices(found[order.orderId!]?.fields ?? [])));
      setSending({ done: i + 1, total: matching.length });
    }

    setPreviews(found);
    setQueue(toReview);
    setIndex(0);
    const first = toReview[0];
    if (first) setChoices(defaultChoices(found[first.orderId!]?.fields ?? []));
    setSending(null);
  };

  const next = (order: OrderDto, outcome: Outcome) => {
    record(order, outcome);
    const following = queue[index + 1];
    setIndex(index + 1);
    if (following) setChoices(defaultChoices(previews[following.orderId!]?.fields ?? []));
  };

  const send = async (order: OrderDto) => {
    setBusy(true);
    try {
      next(order, await deliver(order, choices));
    } finally {
      setBusy(false);
    }
  };

  const fields = preview?.fields ?? [];
  const channel = directDelivery(preview);
  const summary = pending
    ? directSummary([...pending.matching, ...pending.toReview], pending.previews)
    : null;
  const count = (outcome: Outcome) => Object.values(outcomes).filter(o => o === outcome).length;

  return (
    <>
      <Button variant="primary" onClick={open} testId="invoice-wizard-open">
        {t('open')}
      </Button>
      <Drawer isOpen={isOpen} onClose={() => setIsOpen(false)} size="lg">
        <Drawer.Header as="h2">{t('title')}</Drawer.Header>
        <Drawer.Body>
          {step === 'loading' && <Loading showLabel labels={{ loading: t('loading') }} />}

          {step === 'drafts' && (
            <Stack gap="sm">
              <Text>{t('draftsIntro', { count: drafts.length })}</Text>
              <Checkbox
                id="invoice-draft-select-all"
                checked={draftSelected.size === drafts.length}
                onChange={e =>
                  setDraftSelected(
                    e.target.checked ? new Set(drafts.map(o => o.orderId!)) : new Set()
                  )
                }
              >
                <CheckBoxLabel>{t('selectAll', { count: drafts.length })}</CheckBoxLabel>
              </Checkbox>
              {drafts.map(order => (
                <Checkbox
                  key={order.orderId}
                  id={`invoice-draft-${order.orderId}`}
                  checked={draftSelected.has(order.orderId!)}
                  onChange={e => {
                    const nextSelected = new Set(draftSelected);
                    if (e.target.checked) nextSelected.add(order.orderId!);
                    else nextSelected.delete(order.orderId!);
                    setDraftSelected(nextSelected);
                  }}
                >
                  <CheckBoxLabel>
                    {payerOf(order)} · #{order.orderId} ·{' '}
                    {getPaymentMethodLabel(order.paymentMethod)}
                  </CheckBoxLabel>
                </Checkbox>
              ))}
            </Stack>
          )}

          {step === 'verifying' && verifying && (
            <Loading
              showLabel
              labels={{
                loading: t('verifying', { done: verifying.done, total: verifying.total }),
              }}
            />
          )}

          {step === 'select' && orders?.length === 0 && <Text>{t('nothingToInvoice')}</Text>}

          {step === 'select' && orders && orders.length > 0 && (
            <Stack gap="sm">
              <Text>{t('selectIntro')}</Text>
              <Checkbox
                id="invoice-select-all"
                checked={selected.size === orders.length}
                onChange={e =>
                  setSelected(e.target.checked ? new Set(orders.map(o => o.orderId!)) : new Set())
                }
              >
                <CheckBoxLabel>{t('selectAll', { count: orders.length })}</CheckBoxLabel>
              </Checkbox>
              {orders.map(order => (
                <Checkbox
                  key={order.orderId}
                  id={`invoice-order-${order.orderId}`}
                  checked={selected.has(order.orderId!)}
                  onChange={e => {
                    const nextSelected = new Set(selected);
                    if (e.target.checked) nextSelected.add(order.orderId!);
                    else nextSelected.delete(order.orderId!);
                    setSelected(nextSelected);
                  }}
                >
                  <CheckBoxLabel>
                    {payerOf(order)} · #{order.orderId} ·{' '}
                    {getPaymentMethodLabel(order.paymentMethod)}
                  </CheckBoxLabel>
                </Checkbox>
              ))}
            </Stack>
          )}

          {step === 'checking' && checking && (
            <Loading
              showLabel
              labels={{ loading: t('checking', { done: checking.done, total: checking.total }) }}
            />
          )}

          {step === 'sending' && sending && (
            <Loading
              showLabel
              labels={{ loading: t('sending', { done: sending.done, total: sending.total }) }}
            />
          )}

          {step === 'confirm' && summary && (
            <Panel status="warning" accent="flush">
              <p>
                {summary.total === null
                  ? t('confirmDirectNoSum', { count: summary.count })
                  : t('confirmDirect', {
                      count: summary.count,
                      sum: formatPrice(summary.total, undefined, locale),
                    })}
              </p>
            </Panel>
          )}

          {step === 'review' && current && preview && (
            <Stack gap="md">
              <Text>
                {t('progress', { current: index + 1, total: queue.length })}: {payerOf(current)} · #
                {current.orderId}
              </Text>
              <Text>{t('differs')}</Text>
              <CustomerFieldReview fields={fields} choices={choices} onChange={setChoices} />
              <Text>{channel ? t('directNotice', { channel }) : t('draftNotice')}</Text>
            </Stack>
          )}

          {step === 'done' && (
            <Stack gap="sm">
              <Text>
                {t('summary', {
                  sent: count('sent'),
                  skipped: count('skipped'),
                  failed: count('failed'),
                })}
              </Text>
              {!direct && count('sent') > 0 && <Text>{t('draftNotice')}</Text>}
            </Stack>
          )}
        </Drawer.Body>
        <Drawer.Footer>
          {step === 'drafts' && (
            <>
              <Button
                variant="primary"
                disabled={draftSelected.size === 0}
                onClick={() => void verifyDrafts()}
              >
                {t('verifyDrafts', { count: draftSelected.size })}
              </Button>
              <Button variant="secondary" onClick={() => setDrafts([])}>
                {t('skipDrafts')}
              </Button>
            </>
          )}
          {step === 'select' && (
            <Button variant="primary" disabled={selected.size === 0} onClick={() => void start()}>
              {t('start', { count: selected.size })}
            </Button>
          )}
          {step === 'confirm' && pending && (
            <>
              <Button variant="primary" onClick={() => void proceed(pending)}>
                {t('confirmSend')}
              </Button>
              <Button variant="secondary" onClick={back}>
                {t('back')}
              </Button>
            </>
          )}
          {step === 'review' && current && (
            <>
              <Button variant="primary" loading={busy} onClick={() => send(current)}>
                {channel ? t('sendDirect', { channel }) : t('createDraft')}
              </Button>
              <Button variant="secondary" disabled={busy} onClick={() => next(current, 'skipped')}>
                {t('skip')}
              </Button>
            </>
          )}
          {step === 'done' && (
            <Button variant="primary" onClick={() => setIsOpen(false)}>
              {t('close')}
            </Button>
          )}
        </Drawer.Footer>
      </Drawer>
    </>
  );
}
