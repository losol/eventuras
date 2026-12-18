import type {
  OrganizationPaymentMethodDto,
  OrganizationPaymentMethodFormDto,
} from '@/lib/eventuras-sdk';

export type PaymentMethodChange =
  | { field: 'active'; value: boolean }
  | { field: 'adminOnly'; value: boolean }
  | { field: 'isDefault'; value: true };

export type PaymentMethodState = {
  active: boolean;
  adminOnly: boolean;
  isDefault: boolean;
};

export const stateOf = (method: OrganizationPaymentMethodDto): PaymentMethodState => ({
  active: method.active ?? false,
  adminOnly: method.adminOnly ?? false,
  isDefault: method.isDefault ?? false,
});

/** The default must stay active; pick another default before turning it off. */
export const canDeactivate = (method: OrganizationPaymentMethodDto) => !method.isDefault;

/** Only an active method can be the default. */
export const canBeDefault = (method: OrganizationPaymentMethodDto) => method.active === true;

/** The full PUT body for one change, or null when the API would refuse it. */
export const applyChange = (
  method: OrganizationPaymentMethodDto,
  change: PaymentMethodChange
): OrganizationPaymentMethodFormDto | null => {
  const state = stateOf(method);
  if (change.field === 'active' && !change.value && !canDeactivate(method)) return null;
  if (change.field === 'isDefault' && !canBeDefault(method)) return null;
  return { ...state, [change.field]: change.value };
};

/** What the list looks like once the change is saved: a new default unsets the old one. */
export const withChange = (
  methods: OrganizationPaymentMethodDto[],
  provider: OrganizationPaymentMethodDto['provider'],
  change: PaymentMethodChange
): OrganizationPaymentMethodDto[] =>
  methods.map(m => {
    if (m.provider === provider) return { ...m, [change.field]: change.value };
    if (change.field === 'isDefault') return { ...m, isDefault: false };
    return m;
  });
