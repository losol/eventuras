import { systemAdminEmail } from '../../utils/personas';
import { authenticate } from '../web/helpers/auth';

authenticate(systemAdminEmail(), 'tmp/auth/systemadmin.json');
