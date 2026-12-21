import { Link } from '@eventuras/ratio-ui-next/Link';

import type { SearchResultItemDto } from '@/lib/eventuras-sdk';
import { itemLinks, itemText } from '@/lib/search-results';

export type SearchResultItemLabels = {
  open: string;
  admin: string;
};

export interface SearchResultItemProps {
  item: SearchResultItemDto;
  /** Inside /admin a row opens the admin page by default, elsewhere the public one. */
  inAdmin: boolean;
  labels: SearchResultItemLabels;
  /** Keep the links out of the tab order, for the dialog where focus stays in the search field. */
  skipTabStop?: boolean;
  /** Called when one of the links is followed, e.g. to close the dialog. */
  onNavigate?: () => void;
}

/** One search hit: the title opens the default page; events with both pages get "Open" and "Admin". */
export function SearchResultItem({
  item,
  inAdmin,
  labels,
  skipTabStop,
  onNavigate,
}: Readonly<SearchResultItemProps>) {
  const { title, subtitle } = itemText(item);
  const links = itemLinks(item, inAdmin);
  const linkProps =
    skipTabStop || onNavigate
      ? { tabIndex: skipTabStop ? -1 : undefined, onClick: onNavigate }
      : undefined;

  return (
    <div className="relative flex items-center gap-3">
      <div className="min-w-0 flex-1">
        {links.primary ? (
          <Link
            href={links.primary}
            linkOverlay
            className="block truncate font-medium text-(--text) no-underline"
            componentProps={linkProps}
          >
            {title}
          </Link>
        ) : (
          <span className="block truncate font-medium">{title}</span>
        )}
        {subtitle && (
          <span className="block truncate text-sm text-(--text-subtle)">{subtitle}</span>
        )}
      </div>
      {links.publicUrl && links.adminUrl && (
        <span className="relative z-10 flex shrink-0 gap-2">
          <Link
            href={links.publicUrl}
            variant="button-outline"
            size="sm"
            componentProps={linkProps}
          >
            {labels.open}
          </Link>
          <Link href={links.adminUrl} variant="button-outline" size="sm" componentProps={linkProps}>
            {labels.admin}
          </Link>
        </span>
      )}
    </div>
  );
}
