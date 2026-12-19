'use client';
import { useEffect, useState } from 'react';
import { useRouter } from 'next/navigation';
import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { DescriptionList } from '@eventuras/ratio-ui/core/DescriptionList';
import { Loading } from '@eventuras/ratio-ui/core/Loading';
import { Panel, type PanelStatus } from '@eventuras/ratio-ui/core/Panel';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { AlertTriangle, Check, Info, Send } from '@eventuras/ratio-ui/icons';
import { AlertDialog } from '@eventuras/ratio-ui/layout/Dialog';
import { Drawer } from '@eventuras/ratio-ui/layout/Drawer';
import { useToast } from '@eventuras/ratio-ui/toast';

import type { InvoicePreviewDto, OrderDto } from '@/lib/eventuras-sdk';
import { hasSendOutcome, showInvoiceFeedback } from '@/lib/invoice-feedback';
import { canCancelOrder, canInvoiceOrder, canVerifyOrder, orderTotals } from '@/lib/order-rules';
import { getPaymentMethodLabel } from '@/lib/paymentMethod';

import { cancelOrderAction, invoiceOrderAction, verifyOrderAction } from './actions';
import {
  FieldChoices,
  fieldsToUpdate,
  needsReview,
  overwriteAll,
} from '../events/[id]/invoicing/customerFieldChoices';
import { CustomerFieldReview } from '../events/[id]/invoicing/CustomerFieldReview';
import { directDelivery } from '../events/[id]/invoicing/invoiceDelivery';
import { previewInvoice } from '../events/[id]/invoicing/invoicingActions';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { component: 'OrderActionsMenu' },
});

/** Whether the payer's customer exists in the accounting system, and whether it differs. */
/** Whether the invoice goes straight to the customer, or becomes a draft to approve. */
const DeliveryNotice = ({ preview }: { preview: InvoicePreviewDto }) => {
  const t = useTranslations('admin.economy.invoicing');
  const channel = directDelivery(preview);
  return (
    <Panel status={channel ? 'warning' : 'info'} accent="flush" size="sm" className="w-full">
      <p className="flex items-start gap-2">
        <span aria-hidden="true">{channel ? <Send /> : <Info />}</span>
        <span>{channel ? t('directNotice', { channel }) : t('draftNotice')}</span>
      </p>
    </Panel>
  );
};

const CustomerStatus = ({ preview }: { preview: InvoicePreviewDto }) => {
  const t = useTranslations('admin.economy.invoicing');
  let status: PanelStatus = 'info';
  let icon = <Info />;
  let text = t('newCustomer');
  if (!preview.supportsCustomers) {
    text = t('noCustomers');
  } else if (preview.customerExists && needsReview(preview)) {
    status = 'warning';
    icon = <AlertTriangle />;
    text = t('differsOverwrite');
  } else if (preview.customerExists) {
    status = 'success';
    icon = <Check />;
    text = t('noDifferences');
  }

  return (
    <Panel status={status} accent="flush" size="sm">
      <p className="flex items-start gap-2">
        <span aria-hidden="true">{icon}</span>
        <span>{text}</span>
      </p>
    </Panel>
  );
};

export type OrderActionsMenuProps = {
  order: OrderDto;
  /** Inside a drawer: the invoice drawer stacks on it without a second scrim. */
  inDrawer?: boolean;
  onChanged?: () => void;
};
export const OrderActionsMenu = ({ order, inDrawer = false, onChanged }: OrderActionsMenuProps) => {
  const t = useTranslations();
  const locale = useLocale();
  const toast = useToast();
  const [invoiceDrawerOpen, setInvoiceDrawerOpen] = useState(false);
  const [confirmCancelOpen, setConfirmCancelOpen] = useState(false);
  const [cancelling, setCancelling] = useState(false);
  const [preview, setPreview] = useState<InvoicePreviewDto | null>(null);
  const [choices, setChoices] = useState<FieldChoices>({});
  const [verifying, setVerifying] = useState(false);
  const [invoicing, setInvoicing] = useState(false);
  const router = useRouter();
  const shouldShowInvoiceButton = canInvoiceOrder(order);
  const directChannel = directDelivery(preview);
  const changed = () => {
    router.refresh();
    onChanged?.();
  };
  const handleVerifyOrder = async () => {
    if (!order.orderId) {
      logger.error('Order ID is required');
      toast.error('Order ID is required');
      return;
    }

    setVerifying(true);
    const result = await verifyOrderAction(order.orderId).finally(() => setVerifying(false));
    if (!result.success) {
      logger.error({ error: result.error, orderId: order.orderId }, 'Failed to verify order');
      toast.error(result.error.message);
      return;
    }

    logger.info({ orderId: order.orderId }, 'Order verified successfully');
    toast.success(t('admin.orders.details.verifiedToast'));
    changed();
  };

  const handleCancelOrder = async () => {
    if (!order.orderId) return;
    setCancelling(true);
    try {
      const result = await cancelOrderAction(order.orderId);
      if (!result.success) {
        logger.error({ error: result.error, orderId: order.orderId }, 'Failed to cancel order');
        toast.error(t('admin.orders.details.cancelFailed'));
        return;
      }
      logger.info({ orderId: order.orderId }, 'Order cancelled');
      toast.success(t('admin.orders.details.cancelledToast'));
      setConfirmCancelOpen(false);
      changed();
    } finally {
      setCancelling(false);
    }
  };

  // Preview the accounting customer when the drawer opens; differing fields are preselected for update.
  useEffect(() => {
    if (!invoiceDrawerOpen || !shouldShowInvoiceButton || !order.orderId) return;
    let cancelled = false;
    previewInvoice(order.orderId)
      .then(result => {
        if (cancelled) return;
        if (!result.success) {
          toast.error(result.error.message);
          return;
        }
        setPreview(result.data);
        setChoices(overwriteAll(result.data.fields ?? []));
      })
      .catch(error => {
        logger.error({ error, orderId: order.orderId }, 'Failed to preview invoice');
        if (!cancelled) toast.error('Could not check the customer. Please try again.');
      });
    return () => {
      cancelled = true;
    };
  }, [invoiceDrawerOpen, shouldShowInvoiceButton, order.orderId, toast]);

  const handleInvoiceOrder = async () => {
    if (!order.orderId) {
      logger.error('Order ID is required');
      toast.error('Order ID is required');
      return;
    }

    setInvoicing(true);
    try {
      const result = await invoiceOrderAction(order.orderId, fieldsToUpdate(choices));

      if (!result.success) {
        logger.error({ error: result.error, orderId: order.orderId }, 'Failed to create invoice');
        toast.error(result.error.message);
        return;
      }

      logger.info({ orderId: order.orderId }, 'Invoice created successfully');
      // A direct send reports its own outcome.
      if (!hasSendOutcome(result.data)) toast.success(t('admin.orders.details.invoiceSent'));
      showInvoiceFeedback(toast, result.data, {
        sent: t('admin.economy.invoicing.feedback.sent'),
        queued: t('admin.economy.invoicing.feedback.queued'),
        sendFailed: t('admin.economy.invoicing.feedback.sendFailed'),
      });
      setInvoiceDrawerOpen(false);
      setPreview(null);
      changed();
    } catch (error) {
      logger.error({ error, orderId: order.orderId }, 'Failed to create invoice');
      toast.error('An unexpected error occurred');
    } finally {
      setInvoicing(false);
    }
  };
  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        {canVerifyOrder(order.status) && (
          <Button variant="primary" onClick={handleVerifyOrder} loading={verifying}>
            {t('admin.orders.details.verify')}
          </Button>
        )}
        {shouldShowInvoiceButton && (
          <Button variant="primary" onClick={() => setInvoiceDrawerOpen(true)}>
            {t('admin.labels.invoice')}
          </Button>
        )}
        {canCancelOrder(order.status) && (
          <Button variant="danger" onClick={() => setConfirmCancelOpen(true)}>
            {t('admin.orders.details.cancel')}
          </Button>
        )}
      </div>
      <AlertDialog
        isOpen={confirmCancelOpen}
        onClose={() => setConfirmCancelOpen(false)}
        variant="destructive"
        title={t('admin.orders.details.cancelTitle')}
        primaryActionLabel={t('admin.orders.details.cancel')}
        cancelLabel={t('admin.orders.details.cancelKeep')}
        isPrimaryActionDisabled={cancelling}
        autoFocusButton="cancel"
        onPrimaryAction={handleCancelOrder}
      >
        {t('admin.orders.details.cancelBody', { id: order.orderId ?? '' })}
      </AlertDialog>
      {order.status === 'Verified' && !shouldShowInvoiceButton && (
        <Text className="mt-2 text-sm">{t('admin.orders.details.notInvoiceable')}</Text>
      )}
      <Drawer
        isOpen={invoiceDrawerOpen}
        scrim={!inDrawer}
        onClose={() => {
          setInvoiceDrawerOpen(false);
          setPreview(null);
        }}
      >
        <Drawer.Header as="h2">{t('admin.orders.details.invoice')}</Drawer.Header>
        <Drawer.Body>
          <DescriptionList>
            <DescriptionList.Description term={t('common.order.labels.orderId')}>
              {order.orderId}
            </DescriptionList.Description>
            <DescriptionList.Description term={t('common.order.labels.paymentMethod')}>
              {getPaymentMethodLabel(order.paymentMethod)}
            </DescriptionList.Description>
          </DescriptionList>
          <section className="mt-6 space-y-4">
            <h3>{t('admin.economy.invoicing.payer')}</h3>
            <p>
              {order.customerName ?? order.registration?.customerName ?? '–'}
              <br />
              {order.customerEmail ?? order.registration?.customerEmail ?? '–'}
            </p>
            <table className="w-full text-left">
              <thead>
                <tr>
                  <th scope="col">{t('admin.economy.invoicing.product')}</th>
                  <th scope="col">{t('admin.economy.invoicing.quantity')}</th>
                  <th scope="col" className="text-right">
                    {t('admin.economy.invoicing.amount')}
                  </th>
                </tr>
              </thead>
              <tbody>
                {(order.items ?? []).map(line => (
                  <tr key={line.orderLineId}>
                    <td>
                      {line.productName ?? line.product?.name}
                      {(line.productVariantName ?? line.productVariant?.name)
                        ? ` (${line.productVariantName ?? line.productVariant?.name})`
                        : ''}
                    </td>
                    <td>{line.quantity}</td>
                    <td className="text-right tabular-nums">
                      {formatPrice(line.lineTotal ?? 0, undefined, locale)}
                    </td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <th scope="row" colSpan={2}>
                    {t('common.order.labels.totalIncVat')}
                  </th>
                  <td className="text-right tabular-nums">
                    {formatPrice(orderTotals(order).incVat, undefined, locale)}
                  </td>
                </tr>
              </tfoot>
            </table>
            {preview ? (
              <CustomerStatus preview={preview} />
            ) : (
              <Loading showLabel labels={{ loading: t('admin.economy.invoicing.lookingUp') }} />
            )}
            {preview && needsReview(preview) && (
              <CustomerFieldReview
                fields={preview.fields ?? []}
                choices={choices}
                onChange={setChoices}
              />
            )}
          </section>
        </Drawer.Body>
        <Drawer.Footer>
          {preview && <DeliveryNotice preview={preview} />}
          <Button onClick={handleInvoiceOrder} disabled={!preview} loading={invoicing}>
            {directChannel
              ? t('admin.economy.invoicing.sendDirect', { channel: directChannel })
              : t('admin.economy.invoicing.createDraft')}
          </Button>
        </Drawer.Footer>
      </Drawer>
    </>
  );
};
