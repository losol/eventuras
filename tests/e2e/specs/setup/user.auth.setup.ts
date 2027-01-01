import { newRegularEmail } from '../../utils/personas';
import { authenticate } from '../web/helpers/auth';

authenticate(newRegularEmail(), 'tmp/auth/user.json');
