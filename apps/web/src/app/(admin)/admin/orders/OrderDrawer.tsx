'use client';

import { useCallback, useEffect, useState } from 'react';
import { useTranslations } from 'next-intl';

import { Logger } from '@eventuras/logger';
import { Loading } from '@eventuras/ratio-ui/core/Loading';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Drawer } from '@eventuras/ratio-ui/layout/Drawer';
import { cn } from '@eventuras/ratio-ui/utils';
import { Link } from '@eventuras/ratio-ui-next/Link';

import type { OrderDto } from '@/lib/eventuras-sdk';

import { getOrderDetail } from './actions';
import OrderDetails from './OrderDetails';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { component: 'OrderDrawer' },
});

type OrderDrawerProps = {
  /** The order to show; null keeps the drawer closed. */
  orderId: number | null;
  onClose: () => void;
  /** Opened from another drawer: no second scrim over the one below. */
  stacked?: boolean;
};

/** An order in a drawer, loaded by id, with a link to the full order page. */
export function OrderDrawer({ orderId, onClose, stacked = false }: Readonly<OrderDrawerProps>) {
  const t = useTranslations();
  const [reloads, setReloads] = useState(0);
  // Tagged with its id so a switch never shows the previous order for a render.
  const [loaded, setLoaded] = useState<{
    orderId: number;
    order?: OrderDto;
    failed?: boolean;
  } | null>(null);

  useEffect(() => {
    if (orderId === null) return;

    let cancelled = false;
    getOrderDetail(orderId)
      .then(result => {
        if (cancelled) return;
        if (result.success) {
          setLoaded({ orderId, order: result.data });
        } else {
          logger.error({ orderId, error: result.error }, 'Failed to load order');
          setLoaded({ orderId, failed: true });
        }
      })
      .catch(error => {
        logger.error({ orderId, error }, 'Unexpected error loading order');
        if (!cancelled) setLoaded({ orderId, failed: true });
      });

    return () => {
      cancelled = true;
    };
  }, [orderId, reloads]);

  const reload = useCallback(() => setReloads(n => n + 1), []);
  const current = loaded?.orderId === orderId ? loaded : null;

  return (
    <Drawer isOpen={orderId !== null} onClose={onClose} size="lg" scrim={!stacked}>
      <Drawer.Header as="h3">
        {orderId !== null
          ? t('admin.orders.details.title', { id: orderId })
          : t('admin.orders.page.title')}
      </Drawer.Header>
      <Drawer.Body>
        {current === null && <Loading />}
        {current?.failed && <Text color="error">{t('admin.orders.details.loadFailed')}</Text>}
        {current?.order && <OrderDetails order={current.order} admin inDrawer onChanged={reload} />}
      </Drawer.Body>
      <Drawer.Footer>
        {orderId !== null && (
          <Link variant="button-outline" href={`/admin/orders/${orderId}`}>
            {t('admin.orders.details.openFullPage')}
          </Link>
        )}
      </Drawer.Footer>
    </Drawer>
  );
}

type OrderButtonProps = {
  orderId?: number;
  onOpen: (orderId: number) => void;
  className?: string;
};

/** An order number that opens the order drawer. */
export function OrderButton({ orderId, onOpen, className }: Readonly<OrderButtonProps>) {
  const t = useTranslations();
  if (orderId == null) return null;

  return (
    <button
      type="button"
      aria-label={t('admin.orders.details.open', { id: orderId })}
      onClick={event => {
        event.stopPropagation();
        onOpen(orderId);
      }}
      className={cn(
        'cursor-pointer text-left underline decoration-current/30 underline-offset-2 hover:decoration-current',
        className
      )}
    >
      #{orderId}
    </button>
  );
}

export default OrderDrawer;
