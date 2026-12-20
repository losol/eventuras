import type {
  EventInvoicingSetupDto,
  InvoicingSetupProductDto,
  InvoicingSetupProjectDto,
  ProductSetupState,
  ProjectSetupState,
} from '@/lib/eventuras-sdk';

type BadgeStatus = 'neutral' | 'success' | 'warning' | 'error' | 'info';

/** Where the wizard stands on the accounting setup. */
export type SetupGate =
  /** No accounting system: nothing to check. */
  | 'skip'
  /** Everything invoices need is there. */
  | 'ready'
  /** Something must be created before invoicing. */
  | 'missing';

export function setupGate(setup: EventInvoicingSetupDto): SetupGate {
  if (!setup.configured) return 'skip';
  return setup.ready && !hasMissingProducts(setup) ? 'ready' : 'missing';
}

/** Invoicing may go on: no accounting system, or nothing is missing in it. */
export const canInvoice = (setup: EventInvoicingSetupDto): boolean =>
  setupGate(setup) !== 'missing';

export const hasMissingProducts = (setup: EventInvoicingSetupDto): boolean =>
  (setup.products ?? []).some(p => p.state === 'Missing');

/** The one-line note for a ready setup: the project code, or why there is none. */
export type ProjectNote =
  | { kind: 'code'; code: string }
  | { kind: 'disabled' }
  | { kind: 'unavailable'; message: string | null }
  | { kind: 'none' };

export function projectNote(project: InvoicingSetupProjectDto | null | undefined): ProjectNote {
  switch (project?.state) {
    case 'Exists':
    case 'Missing':
      return project.code ? { kind: 'code', code: project.code } : { kind: 'none' };
    case 'Disabled':
      return { kind: 'disabled' };
    case 'Unavailable':
      return { kind: 'unavailable', message: project.message ?? null };
    default:
      return { kind: 'none' };
  }
}

/** Badge text key and colour for a project or product state. */
export type StateBadge = {
  key: 'exists' | 'missing' | 'disabled' | 'unavailable';
  status: BadgeStatus;
};

const PROJECT_BADGES: Record<ProjectSetupState, StateBadge> = {
  Exists: { key: 'exists', status: 'success' },
  Missing: { key: 'missing', status: 'warning' },
  Disabled: { key: 'disabled', status: 'neutral' },
  Unavailable: { key: 'unavailable', status: 'warning' },
};

const PRODUCT_BADGES: Record<ProductSetupState, StateBadge> = {
  Exists: { key: 'exists', status: 'success' },
  Missing: { key: 'missing', status: 'warning' },
};

export const projectBadge = (state: ProjectSetupState | undefined): StateBadge | null =>
  state ? PROJECT_BADGES[state] : null;

export const productBadge = (state: ProductSetupState | undefined): StateBadge | null =>
  state ? PRODUCT_BADGES[state] : null;

/** A stable key for a product row; a variant is its own product in the accounting system. */
export const productKey = (product: InvoicingSetupProductDto): string =>
  `${product.productId}-${product.productVariantId ?? 'base'}`;
