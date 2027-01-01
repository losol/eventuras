import { adminEmail } from '../../utils/personas';
import { authenticate } from '../web/helpers/auth';

authenticate(adminEmail(), 'tmp/auth/admin.json');
