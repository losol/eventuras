'use client';
import React, { useEffect, useState } from 'react';
import { useRouter } from 'next/navigation';
import { useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { DescriptionList } from '@eventuras/ratio-ui/core/DescriptionList';
import { Loading } from '@eventuras/ratio-ui/core/Loading';
import { Panel, type PanelStatus } from '@eventuras/ratio-ui/core/Panel';
import { AlertTriangle, Check, Info } from '@eventuras/ratio-ui/icons';
import { Drawer } from '@eventuras/ratio-ui/layout/Drawer';
import { useToast } from '@eventuras/ratio-ui/toast';

import { InvoicePreviewDto, OrderDto, OrderLineDto, PaymentProvider } from '@/lib/eventuras-sdk';
import { showInvoiceFeedback } from '@/lib/invoice-feedback';

import { invoiceOrderAction, verifyOrderAction } from './actions';
import {
  FieldChoices,
  fieldsToUpdate,
  needsReview,
  overwriteAll,
} from '../events/[id]/invoicing/customerFieldChoices';
import { CustomerFieldReview } from '../events/[id]/invoicing/CustomerFieldReview';
import { previewInvoice } from '../events/[id]/invoicing/invoicingActions';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { component: 'OrderActionsMenu' },
});
const linePrice = (line: OrderLineDto) =>
  (line.productVariant?.price ?? line.product?.price ?? 0) * (line.quantity ?? 0);

/** Whether the payer's customer exists in the accounting system, and whether it differs. */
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
};
export const OrderActionsMenu = ({ order }: OrderActionsMenuProps) => {
  const t = useTranslations();
  const toast = useToast();
  const [invoiceDrawerOpen, setInvoiceDrawerOpen] = useState(false);
  const [preview, setPreview] = useState<InvoicePreviewDto | null>(null);
  const [choices, setChoices] = useState<FieldChoices>({});
  const [verifying, setVerifying] = useState(false);
  const [invoicing, setInvoicing] = useState(false);
  const router = useRouter();
  logger.info({ order: order, registration: order.registration }, 'Order details');
  const invoicablePaymentMethods: PaymentProvider[] = [
    'PowerOfficeEmailInvoice',
    'PowerOfficeEHFInvoice',
  ];
  const isOrderVerified = order.status === 'Verified';
  const hasInvoicablePaymentMethod =
    order.paymentMethod != null && invoicablePaymentMethods.includes(order.paymentMethod);
  const shouldShowInvoiceButton = isOrderVerified && hasInvoicablePaymentMethod;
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
    toast.success(result.message ?? 'Order verified');
    router.refresh();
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
      toast.success('Invoice sent to accounting system');
      showInvoiceFeedback(toast, result.data);
      setInvoiceDrawerOpen(false);
      setPreview(null);
      router.refresh();
    } catch (error) {
      logger.error({ error, orderId: order.orderId }, 'Failed to create invoice');
      toast.error('An unexpected error occurred');
    } finally {
      setInvoicing(false);
    }
  };
  return (
    <>
      {order.status === 'Draft' && (
        <Button variant="primary" onClick={handleVerifyOrder} loading={verifying}>
          Verify
        </Button>
      )}
      {order.status !== 'Draft' && (
        <Button variant="primary" onClick={() => setInvoiceDrawerOpen(!invoiceDrawerOpen)}>
          {t('admin.labels.invoice')}
        </Button>
      )}
      <Drawer
        isOpen={invoiceDrawerOpen}
        onClose={() => {
          setInvoiceDrawerOpen(false);
          setPreview(null);
        }}
      >
        <Drawer.Header as="h2">Invoice</Drawer.Header>
        <Drawer.Body>
          <DescriptionList>
            <DescriptionList.Description term="Order">{order.orderId}</DescriptionList.Description>
            <DescriptionList.Description term="PaymentMethod">
              {order.paymentMethod}
            </DescriptionList.Description>
            <DescriptionList.Description term="Log">{order.log}</DescriptionList.Description>
          </DescriptionList>
          {shouldShowInvoiceButton && (
            <section className="mt-6 space-y-4">
              <h3>{t('admin.economy.invoicing.payer')}</h3>
              <p>
                {order.registration?.customerName ?? '–'}
                <br />
                {order.registration?.customerEmail ?? '–'}
              </p>
              <table className="w-full text-left">
                <thead>
                  <tr>
                    <th scope="col">{t('admin.economy.invoicing.product')}</th>
                    <th scope="col">{t('admin.economy.invoicing.quantity')}</th>
                    <th scope="col">{t('admin.economy.invoicing.amount')}</th>
                  </tr>
                </thead>
                <tbody>
                  {(order.items ?? []).map(line => (
                    <tr key={line.orderLineId}>
                      <td>
                        {line.product?.name}
                        {line.productVariant?.name ? ` (${line.productVariant.name})` : ''}
                      </td>
                      <td>{line.quantity}</td>
                      <td>{formatPrice(linePrice(line))}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <th scope="row" colSpan={2}>
                      {t('admin.economy.invoicing.total')}
                    </th>
                    <td>
                      {formatPrice((order.items ?? []).reduce((sum, l) => sum + linePrice(l), 0))}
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
          )}
        </Drawer.Body>
        {shouldShowInvoiceButton && (
          <Drawer.Footer>
            <Button onClick={handleInvoiceOrder} disabled={!preview} loading={invoicing}>
              Send to accounting system (
              {order.paymentMethod === 'PowerOfficeEmailInvoice' ? 'email' : 'ehf'})
            </Button>
          </Drawer.Footer>
        )}
      </Drawer>
    </>
  );
};
