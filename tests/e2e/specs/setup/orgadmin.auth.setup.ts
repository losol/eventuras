import { test as setup } from '@playwright/test';

import { ORG_ADMIN_SKIP_REASON, orgAdminEmail } from '../../utils/personas';
import { authenticate } from '../web/helpers/auth';

const email = orgAdminEmail();

if (email) {
  authenticate(email, 'tmp/auth/orgadmin.json');
} else {
  setup('authenticate', () => setup.skip(true, ORG_ADMIN_SKIP_REASON));
}
