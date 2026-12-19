'use client';

import { useTransition } from 'react';
import { usePathname, useRouter, useSearchParams } from 'next/navigation';
import { useTranslations } from 'next-intl';

import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { ToggleButtonGroup } from '@eventuras/ratio-ui/core/ToggleButtonGroup';
import { SearchField } from '@eventuras/ratio-ui/forms/SearchField';

import EventLookup from '@/components/event/EventLookup';
import { type ListFilterChange, listFilterHref } from '@/lib/admin-list-filters';

export type AdminListFiltersProps = {
  /** Tab keys in display order; labels come from `admin.listFilters.<tabsLabelKey>.<key>`. */
  tabs: readonly string[];
  tabsLabelKey: 'orderStatus' | 'registrationStatus';
  status: string;
  q?: string;
  event?: { id: number; title: string | null };
  /** Names the list for the search and status controls, e.g. "Ordre". */
  listName: string;
};

/** Status tabs, search and event filter for an admin list; the state lives in the URL. */
export function AdminListFilters({
  tabs,
  tabsLabelKey,
  status,
  q,
  event,
  listName,
}: Readonly<AdminListFiltersProps>) {
  const t = useTranslations();
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const [isPending, startTransition] = useTransition();

  const apply = (change: ListFilterChange, { replace = false } = {}) => {
    const href = `${pathname}${listFilterHref(searchParams.toString(), change)}`;
    startTransition(() => (replace ? router.replace(href) : router.push(href)));
  };

  const options = tabs.map(key => ({
    value: key,
    label: t(`admin.listFilters.${tabsLabelKey}.${key}`),
  }));

  return (
    <div className="mb-4 space-y-4" aria-busy={isPending}>
      <div className="overflow-x-auto">
        <ToggleButtonGroup
          options={options}
          selectedKeys={[status]}
          onSelectionChange={keys => {
            const [next] = keys;
            if (next !== undefined && next !== status) apply({ status: String(next) });
          }}
          disallowEmptySelection
          aria-label={t('admin.listFilters.statusLabel', { list: listName })}
          testId="admin-list-status-filter"
        />
      </div>
      <div className="flex flex-wrap items-end gap-4">
        <div className="w-full max-w-md">
          <SearchField
            value={q ?? ''}
            onChange={value => apply({ q: value }, { replace: true })}
            placeholder={t('admin.listFilters.searchPlaceholder')}
            aria-label={t('admin.listFilters.searchLabel', { list: listName })}
            labels={{ clear: t('admin.listFilters.clearSearch') }}
            testId="admin-list-search"
          />
        </div>
        {event ? (
          <div className="flex items-center gap-2">
            <span className="text-sm">{t('admin.listFilters.eventLabel')}:</span>
            <Badge variant="soft">{event.title ?? `#${event.id}`}</Badge>
            <Button
              variant="text"
              size="sm"
              onPress={() => apply({ eventId: null })}
              aria-label={t('admin.listFilters.clearEvent')}
              testId="admin-list-clear-event"
            >
              {t('admin.listFilters.clear')}
            </Button>
          </div>
        ) : (
          <div className="w-72">
            <EventLookup
              id="admin-list-event-filter"
              label={t('admin.listFilters.eventLabel')}
              placeholder={t('admin.listFilters.eventPlaceholder')}
              onEventSelected={selected => {
                if (selected.id) apply({ eventId: selected.id });
              }}
            />
          </div>
        )}
      </div>
    </div>
  );
}
