import { getTranslations } from 'next-intl/server';

import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Panel } from '@eventuras/ratio-ui/core/Panel';
import { Container } from '@eventuras/ratio-ui/layout/Container';
import { Section } from '@eventuras/ratio-ui/layout/Section';

import { getV3OrganizationPaymentMethods } from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

import { PaymentMethodsTable } from './PaymentMethodsTable';

const PaymentMethodsContent = async () => {
  const t = await getTranslations('admin.paymentMethods');

  let organizationId: number;
  try {
    organizationId = getOrganizationId();
  } catch {
    return <Panel status="warning">{t('noOrganization')}</Panel>;
  }

  const response = await getV3OrganizationPaymentMethods({
    headers: { 'Eventuras-Org-Id': organizationId },
  });

  if (response.error || !response.data) {
    return <Panel status="error">{t('error')}</Panel>;
  }
  if (response.data.length === 0) {
    return <Panel status="info">{t('empty')}</Panel>;
  }
  return <PaymentMethodsTable methods={response.data} />;
};

/** The payment methods the current organization offers when people register. */
const AdminPaymentMethodsPage = async () => {
  const t = await getTranslations('admin.paymentMethods');
  return (
    <>
      <Section className="py-8">
        <Container>
          <Heading as="h1">{t('title')}</Heading>
          <p className="max-w-prose text-sm">{t('description')}</p>
        </Container>
      </Section>
      <Section>
        <Container>
          <PaymentMethodsContent />
        </Container>
      </Section>
    </>
  );
};

export default AdminPaymentMethodsPage;
