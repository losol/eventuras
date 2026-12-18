'use client';

import { useState } from 'react';
import { useRouter } from 'next/navigation';
import { useTranslations } from 'next-intl';

import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { TextField } from '@eventuras/ratio-ui/forms';
import { useToast } from '@eventuras/ratio-ui/toast';

import type { OrderDto } from '@/lib/eventuras-sdk';

import { patchOrder } from './actions';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { component: 'OrderComments' },
});

type OrderCommentsProps = {
  order: OrderDto;
  /** False once the order is locked; the comment is then shown as text. */
  editable: boolean;
  onSaved?: () => void;
};

/** The order's comment, editable while the API still accepts changes to the order. */
export function OrderComments({ order, editable, onSaved }: Readonly<OrderCommentsProps>) {
  const t = useTranslations('admin.orders.details');
  const toast = useToast();
  const router = useRouter();
  const saved = order.comments ?? '';
  const [value, setValue] = useState(saved);
  const [saving, setSaving] = useState(false);
  const fieldId = `order-${order.orderId}-comments`;

  if (!editable) {
    return saved ? (
      <section>
        <h3 className="font-semibold">{t('comments')}</h3>
        <p className="whitespace-pre-wrap">{saved}</p>
      </section>
    ) : null;
  }

  const save = async () => {
    if (!order.orderId) return;
    setSaving(true);
    try {
      const result = await patchOrder(order.orderId, { comments: value });
      if (!result.success) {
        logger.error({ error: result.error, orderId: order.orderId }, 'Failed to save comment');
        toast.error(t('saveFailed'));
        return;
      }
      logger.info({ orderId: order.orderId }, 'Order comment saved');
      toast.success(t('commentsSaved'));
      router.refresh();
      onSaved?.();
    } finally {
      setSaving(false);
    }
  };

  return (
    <form
      onSubmit={event => {
        event.preventDefault();
        void save();
      }}
    >
      <TextField
        id={fieldId}
        name="comments"
        label={t('comments')}
        multiline
        rows={3}
        value={value}
        onChange={event => setValue(event.target.value)}
      />
      <Button type="submit" variant="outline" loading={saving} disabled={saving || value === saved}>
        {t('saveComments')}
      </Button>
    </form>
  );
}

export default OrderComments;
