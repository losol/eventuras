'use client';
import { useState } from 'react';
import { useRouter, useSearchParams } from 'next/navigation';
import { useTranslations } from 'next-intl';

import { formatDateSpan } from '@eventuras/core/datetime';
import { createColumnHelper, DataTable } from '@eventuras/datatable';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Pagination } from '@eventuras/ratio-ui/core/Pagination';

import { UserName } from '@/components/admin/user';
import type { OrderDto } from '@/lib/eventuras-sdk';
import { orderBadgeStatus, orderStatusLabelKey } from '@/lib/order-rules';

import { OrderButton, OrderDrawer } from './OrderDrawer';

const columnHelper = createColumnHelper<OrderDto>();
// Module-level, so the table doesn't remount the cell on every render.
const UserCell = ({ row }: { row: { original: OrderDto } }) => (
  <UserName user={row.original.user} />
);

type Translate = ReturnType<typeof useTranslations>;

const ViewButton = ({
  order,
  onOpen,
}: Readonly<{ order: OrderDto; onOpen: (id: number) => void }>) => {
  const t = useTranslations();
  return (
    <div className="flex flex-row">
      <Button variant="outline" onClick={() => order.orderId != null && onOpen(order.orderId)}>
        {t('common.labels.view')}
      </Button>
    </div>
  );
};

const buildColumns = (t: Translate, onOpen: (id: number) => void) => [
  columnHelper.accessor('orderId', {
    header: t('common.orders.labels.id').toString(),
    cell: info => <OrderButton orderId={info.getValue()} onOpen={onOpen} />,
  }),
  columnHelper.accessor('user.name', {
    header: t('common.labels.name').toString(),
    cell: UserCell,
  }),
  columnHelper.accessor('time', {
    header: t('common.orders.labels.time').toString(),
    cell: info => formatDateSpan(info.row.original.time!.toString(), null, { showTime: true }),
  }),
  columnHelper.accessor('status', {
    header: t('common.registrations.labels.status').toString(),
    cell: info => (
      <Badge variant="soft" status={orderBadgeStatus(info.getValue())}>
        {t(orderStatusLabelKey(info.getValue()))}
      </Badge>
    ),
  }),
  columnHelper.display({
    id: 'actions',
    header: t('admin.eventColumns.actions').toString(),
    cell: info => <ViewButton order={info.row.original} onOpen={onOpen} />,
  }),
];
type OrdersTableProps = {
  orders: OrderDto[];
  currentPage: number;
  totalPages: number;
};
export default function OrdersTable({
  orders,
  currentPage,
  totalPages,
}: Readonly<OrdersTableProps>) {
  const t = useTranslations();
  const router = useRouter();
  const searchParams = useSearchParams();
  const [openOrderId, setOpenOrderId] = useState<number | null>(null);
  const handlePageChange = (newPage: number) => {
    const params = new URLSearchParams(searchParams);
    params.set('page', newPage.toString());
    router.push(`?${params.toString()}`);
  };
  const columns = buildColumns(t, setOpenOrderId);
  return (
    <>
      <DataTable data={orders} columns={columns} />
      <Pagination
        currentPage={currentPage}
        totalPages={totalPages}
        onPreviousPageClick={() => handlePageChange(currentPage - 1)}
        onNextPageClick={() => handlePageChange(currentPage + 1)}
      />
      <OrderDrawer orderId={openOrderId} onClose={() => setOpenOrderId(null)} />
    </>
  );
}
