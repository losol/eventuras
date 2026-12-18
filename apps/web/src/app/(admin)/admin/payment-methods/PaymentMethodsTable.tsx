'use client';

import { useOptimistic, useTransition } from 'react';
import { useRouter } from 'next/navigation';
import { useTranslations } from 'next-intl';

import { Table } from '@eventuras/ratio-ui/core/Table';
import { Switch } from '@eventuras/ratio-ui/forms';
import { useToast } from '@eventuras/ratio-ui/toast';

import { type OrganizationPaymentMethodDto, PaymentProviderType } from '@/lib/eventuras-sdk';

import { updatePaymentMethod } from './actions';
import {
  applyChange,
  canBeDefault,
  canDeactivate,
  type PaymentMethodChange,
  withChange,
} from './paymentMethodState';

/** The organization's payment methods; each change is saved right away. */
export function PaymentMethodsTable({
  methods,
}: Readonly<{ methods: OrganizationPaymentMethodDto[] }>) {
  const t = useTranslations('admin.paymentMethods');
  const toast = useToast();
  const router = useRouter();
  const [pending, startTransition] = useTransition();
  const [shown, setShown] = useOptimistic(methods);

  const change = (method: OrganizationPaymentMethodDto, next: PaymentMethodChange) => {
    const body = applyChange(method, next);
    if (!method.provider || !body) return;
    const provider = method.provider;
    startTransition(async () => {
      setShown(current => withChange(current, provider, next));
      const result = await updatePaymentMethod(provider, body);
      if (!result.success) {
        toast.error(result.error.message);
        return;
      }
      toast.success(t('saved'));
      router.refresh();
    });
  };

  return (
    <Table>
      <Table.Caption className="sr-only">{t('caption')}</Table.Caption>
      <Table.Header>
        <Table.Row>
          <Table.HeadCell scope="col">{t('method')}</Table.HeadCell>
          <Table.HeadCell scope="col">{t('type')}</Table.HeadCell>
          <Table.HeadCell scope="col">{t('active')}</Table.HeadCell>
          <Table.HeadCell scope="col">{t('adminOnly')}</Table.HeadCell>
          <Table.HeadCell scope="col">{t('default')}</Table.HeadCell>
        </Table.Row>
      </Table.Header>
      <Table.Body>
        {shown.map(method => {
          const name = method.name ?? method.provider ?? '';
          return (
            <Table.Row key={method.provider}>
              <Table.HeadCell scope="row">{name}</Table.HeadCell>
              <Table.Cell>
                {method.type === PaymentProviderType.INVOICE ? t('invoice') : t('direct')}
              </Table.Cell>
              <Table.Cell>
                <Switch
                  size="sm"
                  isSelected={method.active ?? false}
                  isDisabled={pending || !canDeactivate(method)}
                  onChange={value => change(method, { field: 'active', value })}
                >
                  <span className="sr-only">{t('activeLabel', { name })}</span>
                </Switch>
              </Table.Cell>
              <Table.Cell>
                <Switch
                  size="sm"
                  isSelected={method.adminOnly ?? false}
                  isDisabled={pending}
                  onChange={value => change(method, { field: 'adminOnly', value })}
                >
                  <span className="sr-only">{t('adminOnlyLabel', { name })}</span>
                </Switch>
              </Table.Cell>
              <Table.Cell>
                {/* Native radio: one group across rows; ratio-ui's RadioGroup renders cards. */}
                <input
                  type="radio"
                  name="default-payment-method"
                  className="h-4 w-4"
                  value={method.provider}
                  checked={method.isDefault ?? false}
                  disabled={pending || !canBeDefault(method)}
                  aria-label={t('defaultLabel', { name })}
                  onChange={() => change(method, { field: 'isDefault', value: true })}
                />
              </Table.Cell>
            </Table.Row>
          );
        })}
      </Table.Body>
    </Table>
  );
}
