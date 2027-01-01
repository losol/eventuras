'use client';
import { useState } from 'react';
import { useRouter, useSearchParams } from 'next/navigation';
import { useLocale, useTranslations } from 'next-intl';

import { createColumnHelper, DataTable } from '@eventuras/datatable';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Pagination } from '@eventuras/ratio-ui/core/Pagination';
import { Link } from '@eventuras/ratio-ui-next/Link';

import { UserName } from '@/components/admin/user';
import type { RegistrationDto } from '@/lib/eventuras-sdk';
import { registrationBadgeStatus } from '@/utils/registration-helpers';

import { formatRegistrationTime } from './Registration';
import RegistrationDrawer from './RegistrationDrawer';

const columnHelper = createColumnHelper<RegistrationDto>();
// Module-level, so the table doesn't remount the cell on every render.
const UserCell = ({ row }: { row: { original: RegistrationDto } }) => (
  <UserName user={row.original.user} />
);
const EventCell = ({ row }: { row: { original: RegistrationDto } }) => {
  const event = row.original.event;
  return event?.id ? (
    <Link href={`/admin/events/${event.id}`}>{event.title}</Link>
  ) : (
    (event?.title ?? null)
  );
};
const StatusCell = ({ row }: { row: { original: RegistrationDto } }) => {
  const t = useTranslations();
  const status = row.original.status;
  return status ? (
    <Badge variant="soft" status={registrationBadgeStatus(status)}>
      {t(`common.registrations.labels.${status.charAt(0).toLowerCase()}${status.slice(1)}`)}
    </Badge>
  ) : null;
};
type RegistrationsTableProps = {
  registrations: RegistrationDto[];
  currentPage: number;
  totalPages: number;
};
export default function RegistrationsTable({
  registrations,
  currentPage,
  totalPages,
}: Readonly<RegistrationsTableProps>) {
  const t = useTranslations();
  const locale = useLocale();
  const router = useRouter();
  const searchParams = useSearchParams();
  const [selectedRegistrationId, setSelectedRegistrationId] = useState<number | null>(null);
  const handlePageChange = (newPage: number) => {
    const params = new URLSearchParams(searchParams);
    params.set('page', newPage.toString());
    router.push(`?${params.toString()}`);
  };
  const openDrawer = (registrationId: number | undefined) => {
    if (registrationId !== undefined) {
      setSelectedRegistrationId(registrationId);
    }
  };
  const columns = [
    columnHelper.accessor('registrationId', {
      header: t('common.orders.labels.id').toString(),
      cell: info => info.getValue(),
    }),
    columnHelper.accessor('user.name', {
      header: t('common.labels.name').toString(),
      cell: UserCell,
    }),
    columnHelper.accessor('event.title', {
      header: t('common.registrations.labels.eventTitle').toString(),
      cell: EventCell,
    }),
    columnHelper.accessor('registrationTime', {
      header: t('common.registrations.labels.registeredAt').toString(),
      cell: info => formatRegistrationTime(info.getValue(), locale),
    }),
    columnHelper.accessor('status', {
      header: t('common.registrations.labels.status').toString(),
      cell: StatusCell,
    }),
    columnHelper.display({
      id: 'actions',
      header: t('admin.eventColumns.actions').toString(),
      cell: info => (
        <div className="flex flex-row">
          <Button variant="outline" onClick={() => openDrawer(info.row.original.registrationId)}>
            {t('common.labels.view')}
          </Button>
        </div>
      ),
    }),
  ];
  return (
    <>
      <DataTable data={registrations} columns={columns} />
      <Pagination
        currentPage={currentPage}
        totalPages={totalPages}
        onPreviousPageClick={() => handlePageChange(currentPage - 1)}
        onNextPageClick={() => handlePageChange(currentPage + 1)}
      />
      <RegistrationDrawer
        registrationId={selectedRegistrationId}
        isOpen={selectedRegistrationId !== null}
        onClose={() => setSelectedRegistrationId(null)}
      />
    </>
  );
}
