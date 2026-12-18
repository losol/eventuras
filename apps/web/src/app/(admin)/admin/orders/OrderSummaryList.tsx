'use client';

import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { formatDate } from '@eventuras/core/datetime';
import { Badge } from '@eventuras/ratio-ui/core/Badge';

import type { OrderDto } from '@/lib/eventuras-sdk';
import { orderBadgeStatus, orderStatusLabelKey, orderTotals } from '@/lib/order-rules';

import { OrderButton } from './OrderDrawer';

type OrderSummaryListProps = {
  orders: OrderDto[];
  onOpenOrder: (orderId: number) => void;
};

/** One line per order (number, date, total, status); the number opens the order drawer. */
export function OrderSummaryList({ orders, onOpenOrder }: Readonly<OrderSummaryListProps>) {
  const t = useTranslations();
  const locale = useLocale();

  return (
    <ul className="space-y-2">
      {orders.map(order => (
        <li key={order.orderId} className="flex flex-wrap items-center justify-between gap-2">
          <span>
            <OrderButton orderId={order.orderId} onOpen={onOpenOrder} />
            {order.time && (
              <span className="block text-sm">
                {formatDate(order.time, { locale, showTime: true })}
              </span>
            )}
          </span>
          <span className="flex flex-wrap items-center gap-2">
            {(order.totalIncVat != null || (order.items?.length ?? 0) > 0) && (
              <span className="tabular-nums">
                {formatPrice(orderTotals(order).incVat, undefined, locale)}
              </span>
            )}
            <Badge variant="subtle" status={orderBadgeStatus(order.status)}>
              {t(orderStatusLabelKey(order.status))}
            </Badge>
          </span>
        </li>
      ))}
    </ul>
  );
}

export default OrderSummaryList;
