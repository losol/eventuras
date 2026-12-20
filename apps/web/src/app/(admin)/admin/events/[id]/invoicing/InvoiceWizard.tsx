'use client';

import { useRef, useState } from 'react';
import { useTranslations } from 'next-intl';

import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Loading } from '@eventuras/ratio-ui/core/Loading';
import { Panel } from '@eventuras/ratio-ui/core/Panel';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Checkbox, CheckBoxDescription, CheckBoxLabel } from '@eventuras/ratio-ui/forms';
import { Drawer } from '@eventuras/ratio-ui/layout/Drawer';
import { Stack } from '@eventuras/ratio-ui/layout/Stack';

import type { EventInvoicingSetupDto, InvoicePreviewDto, OrderDto } from '@/lib/eventuras-sdk';
import { getPaymentMethodLabel } from '@/lib/paymentMethod';

import { defaultChoices, FieldChoices, fieldsToUpdate, needsReview } from './customerFieldChoices';
import { CustomerFieldReview } from './CustomerFieldReview';
import {
  feedbackNotes,
  isHandled,
  notApprovedOf,
  type SendResult,
  sendResultOf,
} from './invoiceApproval';
import { InvoiceApprovalList } from './InvoiceApprovalList';
import { directDelivery, invoicingMode } from './invoiceDelivery';
import {
  createInvoicingSetup,
  getDraftOrders,
  getInvoiceableOrders,
  getInvoicingSetup,
  previewInvoice,
  sendInvoice,
} from './invoicingActions';
import { canInvoice, setupGate } from './invoicingSetup';
import { InvoicingSetupNote, InvoicingSetupStep } from './InvoicingSetupStep';
import { verifyOrderAction } from '../../../orders/actions';
import { hasNoOrderLines } from '../economyRows';

const logger = Logger.create({
  namespace: 'web:admin:invoicing',
  context: { component: 'InvoiceWizard' },
});

type Outcome = 'sent' | 'skipped' | 'failed' | 'notApproved';

/** Previewed orders: those that match go straight through, the rest wait for a choice. */
type Prepared = {
  matching: OrderDto[];
  toReview: OrderDto[];
  previews: Record<number, InvoicePreviewDto>;
};

/** Invoices sent to customers, each approved on its own card. */
type Approval = {
  orders: OrderDto[];
  previews: Record<number, InvoicePreviewDto>;
};

type Progress = { done: number; total: number };

/** Why an order was not invoiced, shown on its card and in the summary. */
type Failure = { order: OrderDto; message: string };

/** Notes from the accounting system on a created draft. */
type Notes = { order: OrderDto; notes: string[] };

const payerOf = (order: OrderDto) =>
  order.registration?.customerName ?? order.user?.name ?? `#${order.orderId}`;

const blockedIds = (list: OrderDto[]) => new Set(list.filter(hasNoOrderLines).map(o => o.orderId!));

const selectableIds = (list: OrderDto[]) =>
  new Set(list.filter(o => !hasNoOrderLines(o)).map(o => o.orderId!));

/** Scrolls to the first card still waiting and focuses its button, so the admin can go on. */
const focusNextPending = (orderIds: number[]) => {
  const [next] = orderIds;
  if (next === undefined) return;
  requestAnimationFrame(() => {
    const button = document.querySelector<HTMLButtonElement>(
      `[data-testid="invoice-approve-send-${next}"]`
    );
    button?.scrollIntoView({ block: 'center' });
    button?.focus({ preventScroll: true });
  });
};

const choicesFor = (previews: Record<number, InvoicePreviewDto>, order: OrderDto) =>
  defaultChoices(previews[order.orderId!]?.fields ?? []);

export function InvoiceWizard({ eventId }: Readonly<{ eventId: number }>) {
  const t = useTranslations('admin.economy.invoicing');

  const [isOpen, setIsOpen] = useState(false);
  const [orders, setOrders] = useState<OrderDto[] | null>(null);
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const [queue, setQueue] = useState<OrderDto[]>([]);
  const [index, setIndex] = useState(0);
  const [previews, setPreviews] = useState<Record<number, InvoicePreviewDto>>({});
  const [choices, setChoices] = useState<FieldChoices>({});
  const [checking, setChecking] = useState<Progress | null>(null);
  const [busy, setBusy] = useState(false);
  const [outcomes, setOutcomes] = useState<Record<number, Outcome>>({});
  const [drafts, setDrafts] = useState<OrderDto[]>([]);
  const [draftSelected, setDraftSelected] = useState<Set<number>>(new Set());
  const [verifying, setVerifying] = useState<Progress | null>(null);
  const [sending, setSending] = useState<Progress | null>(null);
  const [direct, setDirect] = useState(false);
  const [approval, setApproval] = useState<Approval | null>(null);
  const [approvalChoices, setApprovalChoices] = useState<Record<number, FieldChoices>>({});
  const [results, setResults] = useState<Record<number, SendResult>>({});
  const [sendingId, setSendingId] = useState<number | null>(null);
  const [notApproved, setNotApproved] = useState<OrderDto[]>([]);
  const [failures, setFailures] = useState<Record<number, Failure>>({});
  const [notes, setNotes] = useState<Record<number, Notes>>({});
  // Shown inline: toasts sit bottom right, over the drawer's buttons.
  const [notice, setNotice] = useState<string | null>(null);
  // null while loading; the setup gates every other step.
  const [setup, setSetup] = useState<EventInvoicingSetupDto | null>(null);
  const [setupError, setSetupError] = useState<string | null>(null);
  const [creatingSetup, setCreatingSetup] = useState(false);
  // Guards against a second send starting before the disabled buttons have rendered.
  const inFlight = useRef(false);

  const current = queue[index];
  const preview = current ? previews[current.orderId!] : undefined;
  const step = (() => {
    if (setupError || (setup && !canInvoice(setup))) return 'setup';
    if (setup === null) return 'setupLoading';
    if (orders === null) return 'loading';
    if (verifying) return 'verifying';
    if (drafts.length > 0) return 'drafts';
    if (checking) return 'checking';
    if (sending) return 'sending';
    if (approval) return 'approve';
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
    setApproval(null);
    setResults({});
    setNotApproved([]);
    setFailures({});
    setNotes({});
    setNotice(null);
    setDirect(false);
    setSetup(null);
    setSetupError(null);
    await Promise.all([loadSetup(), loadDraftsAndOrders()]);
  };

  const loadSetup = async () => {
    const result = await getInvoicingSetup(eventId);
    if (result.success) {
      setSetup(result.data);
      setSetupError(null);
    } else {
      setSetupError(result.error.message);
    }
  };

  const loadDraftsAndOrders = async () => {
    const draftResult = await getDraftOrders(eventId);
    if (draftResult.success) {
      setDrafts(draftResult.data);
      setDraftSelected(selectableIds(draftResult.data));
    } else {
      setNotice(draftResult.error.message);
      setDrafts([]);
    }
    await loadOrders();
  };

  const loadOrders = async () => {
    const result = await getInvoiceableOrders(eventId);
    if (!result.success) {
      setNotice(result.error.message);
      setOrders([]);
      return;
    }
    setOrders(result.data);
    setSelected(selectableIds(result.data));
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
    if (failed > 0) setNotice(t('verifyFailed', { count: failed }));
    setOrders(null);
    setDrafts([]);
    setVerifying(null);
    await loadOrders();
  };

  const createSetup = async () => {
    setCreatingSetup(true);
    try {
      const result = await createInvoicingSetup(eventId);
      // The setup step shows the outcome; a toast would cover its buttons.
      if (!result.success) {
        setSetupError(result.error.message);
        return;
      }
      setSetup(result.data);
      setSetupError(canInvoice(result.data) ? null : t('setup.stillMissing'));
    } finally {
      setCreatingSetup(false);
    }
  };

  const record = (order: OrderDto, outcome: Outcome) =>
    setOutcomes(o => ({ ...o, [order.orderId!]: outcome }));

  const fail = (order: OrderDto, message: string) => {
    setFailures(f => ({ ...f, [order.orderId!]: { order, message } }));
    record(order, 'failed');
  };

  const deliver = async (order: OrderDto, fields: FieldChoices) => {
    const result = await sendInvoice(eventId, order.orderId!, fieldsToUpdate(fields));
    if (!result.success) {
      logger.error({ orderId: order.orderId, error: result.error }, 'Failed to send invoice');
    }
    return result;
  };

  /** Draft flow: the outcome goes to the summary instead of a toast. */
  const deliverDraft = async (order: OrderDto, fields: FieldChoices) => {
    const result = await deliver(order, fields);
    if (!result.success) {
      fail(order, result.error.message);
      return false;
    }
    const found = feedbackNotes(result.data);
    if (found.length > 0) setNotes(n => ({ ...n, [order.orderId!]: { order, notes: found } }));
    record(order, 'sent');
    return true;
  };

  // Preview every order first; nothing is sent until the admin has seen where it goes.
  const start = async () => {
    const chosen = (orders ?? []).filter(o => selected.has(o.orderId!));
    const prepared: Prepared = { matching: [], toReview: [], previews: {} };
    setChecking({ done: 0, total: chosen.length });

    for (const [i, order] of chosen.entries()) {
      const result = await previewInvoice(order.orderId!);
      if (!result.success) {
        logger.warn({ orderId: order.orderId, error: result.error }, 'Invoice preview failed');
        fail(order, result.error.message);
      } else {
        prepared.previews[order.orderId!] = result.data;
        (needsReview(result.data) ? prepared.toReview : prepared.matching).push(order);
      }
      setChecking({ done: i + 1, total: chosen.length });
    }

    const mode = invoicingMode(Object.values(prepared.previews));
    setDirect(mode === 'approve');
    setChecking(null);
    if (mode === 'approve') {
      // Orders whose preview failed keep their card, with the reason.
      const previewed = chosen.filter(o => prepared.previews[o.orderId!]);
      setApproval({ orders: chosen, previews: prepared.previews });
      setApprovalChoices(
        Object.fromEntries(previewed.map(o => [o.orderId!, choicesFor(prepared.previews, o)]))
      );
      setResults({});
    } else {
      await createDrafts(prepared);
    }
  };

  // Draft flow: matching orders go straight through, the rest are reviewed one by one.
  const createDrafts = async ({ matching, toReview, previews: found }: Prepared) => {
    setSending({ done: 0, total: matching.length });
    for (const [i, order] of matching.entries()) {
      await deliverDraft(order, choicesFor(found, order));
      setSending({ done: i + 1, total: matching.length });
    }

    setPreviews(found);
    setQueue(toReview);
    setIndex(0);
    const first = toReview[0];
    if (first) setChoices(choicesFor(found, first));
    setSending(null);
  };

  const approveAndSend = async (order: OrderDto) => {
    if (inFlight.current || !approval) return;
    inFlight.current = true;
    const orderId = order.orderId!;
    setSendingId(orderId);
    try {
      const result = await deliver(order, approvalChoices[orderId] ?? {});
      const sendResult: SendResult = result.success
        ? sendResultOf(result.data)
        : { status: 'failed', message: result.error.message };
      if (result.success) logger.info({ orderId, status: sendResult.status }, 'Invoice approved');
      setResults(r => ({ ...r, [orderId]: sendResult }));
      if (isHandled(sendResult)) {
        const done = { ...results, [orderId]: sendResult };
        focusNextPending(
          approval.orders.map(o => o.orderId!).filter(id => !failures[id] && !isHandled(done[id]))
        );
      }
    } finally {
      inFlight.current = false;
      setSendingId(null);
    }
  };

  const finishApproval = () => {
    if (!approval) return;
    // Orders whose preview failed are already recorded.
    const sendable = approval.orders.filter(o => !failures[o.orderId!]);
    for (const order of sendable) {
      const result = results[order.orderId!];
      if (isHandled(result)) record(order, 'sent');
      else if (result) fail(order, result.message ?? t('sendFailed'));
      else record(order, 'notApproved');
    }
    setNotApproved(notApprovedOf(sendable, results));
    setApproval(null);
  };

  const backToSelect = () => {
    setApproval(null);
    setOutcomes({});
    setResults({});
    setFailures({});
  };

  const next = (order: OrderDto, outcome: Outcome) => {
    if (outcome !== 'failed') record(order, outcome);
    const following = queue[index + 1];
    setIndex(index + 1);
    if (following) setChoices(choicesFor(previews, following));
  };

  const send = async (order: OrderDto) => {
    setBusy(true);
    try {
      const sent = await deliverDraft(order, choices);
      next(order, sent ? 'sent' : 'failed');
    } finally {
      setBusy(false);
    }
  };

  const channel = directDelivery(preview);
  const anySent = Object.values(results).some(isHandled);

  return (
    <>
      <Button variant="primary" onClick={open} testId="invoice-wizard-open">
        {t('open')}
      </Button>
      <Drawer isOpen={isOpen} onClose={() => setIsOpen(false)} size="lg">
        <Drawer.Header as="h2">{t('title')}</Drawer.Header>
        <Drawer.Body>
          {step === 'setupLoading' && (
            <Loading showLabel labels={{ loading: t('setup.loading') }} />
          )}

          {step === 'setup' && <InvoicingSetupStep setup={setup} error={setupError} />}

          {step !== 'setup' && setup && setupGate(setup) === 'ready' && (
            <InvoicingSetupNote setup={setup} />
          )}

          {step === 'loading' && <Loading showLabel labels={{ loading: t('loading') }} />}

          {notice && (step === 'select' || step === 'drafts') && (
            <Panel status="warning" accent="flush">
              {notice}
            </Panel>
          )}

          {step === 'drafts' && (
            <OrderChecklist
              idPrefix="invoice-draft"
              intro={t('draftsIntro', { count: drafts.length })}
              orders={drafts}
              blocked={blockedIds(drafts)}
              selected={draftSelected}
              onChange={setDraftSelected}
            />
          )}

          {step === 'verifying' && verifying && (
            <ProgressLabel label={t('verifying', { ...verifying })} />
          )}

          {step === 'select' && orders?.length === 0 && <Text>{t('nothingToInvoice')}</Text>}

          {step === 'select' && orders && orders.length > 0 && (
            <OrderChecklist
              idPrefix="invoice-order"
              intro={t('selectIntro')}
              orders={orders}
              blocked={blockedIds(orders)}
              selected={selected}
              onChange={setSelected}
            />
          )}

          {step === 'checking' && checking && (
            <ProgressLabel label={t('checking', { ...checking })} />
          )}

          {step === 'sending' && sending && <ProgressLabel label={t('sending', { ...sending })} />}

          {step === 'approve' && approval && (
            <InvoiceApprovalList
              orders={approval.orders}
              previews={approval.previews}
              choices={approvalChoices}
              results={results}
              failures={Object.fromEntries(
                Object.entries(failures).map(([id, failure]) => [id, failure.message])
              )}
              sendingId={sendingId}
              onChoicesChange={(orderId, value) =>
                setApprovalChoices(c => ({ ...c, [orderId]: value }))
              }
              onSend={order => void approveAndSend(order)}
            />
          )}

          {step === 'review' && current && preview && (
            <Stack gap="md">
              <Text>
                {t('progress', { current: index + 1, total: queue.length })}: {payerOf(current)} · #
                {current.orderId}
              </Text>
              <Text>{t('differs')}</Text>
              <CustomerFieldReview
                fields={preview.fields ?? []}
                choices={choices}
                onChange={setChoices}
              />
              <Text>{channel ? t('directNotice', { channel }) : t('draftNotice')}</Text>
            </Stack>
          )}

          {step === 'done' && (
            <InvoicingResult
              outcomes={outcomes}
              direct={direct}
              notApproved={notApproved}
              failures={Object.values(failures)}
              notes={Object.values(notes)}
            />
          )}
        </Drawer.Body>
        <Drawer.Footer>
          {step === 'setup' && (
            <>
              {setup ? (
                <Button
                  variant="primary"
                  loading={creatingSetup}
                  onClick={() => void createSetup()}
                >
                  {t('setup.create')}
                </Button>
              ) : (
                <Button
                  variant="primary"
                  onClick={() => {
                    setSetupError(null);
                    void loadSetup();
                  }}
                >
                  {t('setup.retry')}
                </Button>
              )}
              <Button variant="secondary" disabled={creatingSetup} onClick={() => setIsOpen(false)}>
                {t('setup.cancel')}
              </Button>
            </>
          )}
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
          {step === 'approve' && (
            <>
              <Button variant="primary" disabled={sendingId !== null} onClick={finishApproval}>
                {t('approve.finish')}
              </Button>
              {!anySent && (
                <Button variant="secondary" disabled={sendingId !== null} onClick={backToSelect}>
                  {t('back')}
                </Button>
              )}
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

const ProgressLabel = ({ label }: { label: string }) => (
  <Loading showLabel labels={{ loading: label }} />
);

type OrderChecklistProps = {
  idPrefix: string;
  intro: string;
  orders: OrderDto[];
  /** Orders that can't be picked, e.g. without order lines. */
  blocked: ReadonlySet<number>;
  selected: Set<number>;
  onChange: (selected: Set<number>) => void;
};

/** Orders with a checkbox each, and one to pick them all. */
function OrderChecklist({
  idPrefix,
  intro,
  orders,
  blocked,
  selected,
  onChange,
}: Readonly<OrderChecklistProps>) {
  const t = useTranslations('admin.economy.invoicing');
  const selectable = orders.filter(o => !blocked.has(o.orderId!));
  const toggle = (orderId: number, checked: boolean) => {
    const nextSelected = new Set(selected);
    if (checked) nextSelected.add(orderId);
    else nextSelected.delete(orderId);
    onChange(nextSelected);
  };

  return (
    <Stack gap="sm">
      <Text>{intro}</Text>
      <Checkbox
        id={`${idPrefix}-select-all`}
        checked={selectable.length > 0 && selected.size === selectable.length}
        disabled={selectable.length === 0}
        onChange={e =>
          onChange(e.target.checked ? new Set(selectable.map(o => o.orderId!)) : new Set())
        }
      >
        <CheckBoxLabel>{t('selectAll', { count: selectable.length })}</CheckBoxLabel>
      </Checkbox>
      {orders.map(order => (
        <Checkbox
          key={order.orderId}
          id={`${idPrefix}-${order.orderId}`}
          checked={selected.has(order.orderId!)}
          disabled={blocked.has(order.orderId!)}
          onChange={e => toggle(order.orderId!, e.target.checked)}
        >
          <CheckBoxLabel>
            {payerOf(order)} · #{order.orderId} · {getPaymentMethodLabel(order.paymentMethod)}
          </CheckBoxLabel>
          {blocked.has(order.orderId!) && (
            <CheckBoxDescription>{t('noOrderLines')}</CheckBoxDescription>
          )}
        </Checkbox>
      ))}
    </Stack>
  );
}

type InvoicingResultProps = {
  outcomes: Record<number, Outcome>;
  direct: boolean;
  notApproved: OrderDto[];
  failures: Failure[];
  notes: Notes[];
};

/** What happened: counts, and the invoices left unsent because nobody approved them. */
function InvoicingResult({
  outcomes,
  direct,
  notApproved,
  failures,
  notes,
}: Readonly<InvoicingResultProps>) {
  const t = useTranslations('admin.economy.invoicing');
  const count = (outcome: Outcome) => Object.values(outcomes).filter(o => o === outcome).length;

  return (
    <Stack gap="sm">
      <Text>
        {t('summary', { sent: count('sent'), skipped: count('skipped'), failed: count('failed') })}
      </Text>
      {!direct && count('sent') > 0 && <Text>{t('draftNotice')}</Text>}
      {failures.length > 0 && (
        <section aria-labelledby="invoice-failed">
          <Heading as="h3" size="sm" id="invoice-failed">
            {t('failedList', { count: failures.length })}
          </Heading>
          <ul className="list-disc pl-5">
            {failures.map(({ order, message }) => (
              <li key={order.orderId}>
                {payerOf(order)} · #{order.orderId}: {message}
              </li>
            ))}
          </ul>
          <Text>{t('failedNote')}</Text>
        </section>
      )}
      {notes.length > 0 && (
        <section aria-labelledby="invoice-notes">
          <Heading as="h3" size="sm" id="invoice-notes">
            {t('notesHeading')}
          </Heading>
          <ul className="list-disc pl-5">
            {notes.map(({ order, notes: messages }) => (
              <li key={order.orderId}>
                {payerOf(order)} · #{order.orderId}: {messages.join(' ')}
              </li>
            ))}
          </ul>
        </section>
      )}
      {notApproved.length > 0 && (
        <section aria-labelledby="invoice-not-approved">
          <Heading as="h3" size="sm" id="invoice-not-approved">
            {t('approve.notApproved', { count: notApproved.length })}
          </Heading>
          <ul className="list-disc pl-5">
            {notApproved.map(order => (
              <li key={order.orderId}>
                {payerOf(order)} · #{order.orderId}
              </li>
            ))}
          </ul>
          <Text>{t('approve.notApprovedNote')}</Text>
        </section>
      )}
    </Stack>
  );
}
