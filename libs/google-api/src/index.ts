export {
  createOAuthClient,
  exchangeCodeForTokens,
  generateOAuthConsentUrl,
  refreshOAuthToken,
} from './auth';
export type { GmailAuthClient } from './gmail';
export {
  buildRawMessage,
  createGmailClient,
  decodeMessageData,
  encodeMessage,
  getMessage,
  getPlainTextBody,
  searchMessages,
  sendGmailMessage,
  trashMessage,
  waitForMessage,
} from './gmail';
export {
  createServiceAccountClient,
  createServiceAccountClientFromKey,
} from './service-account';
export type {
  AuthUrlOptions,
  GmailClient,
  GmailGetMessageOptions,
  GmailMessage,
  GmailMessageAddress,
  GmailMessagePart,
  GmailRecipient,
  GmailSearchOptions,
  GmailSearchResult,
  GmailSendOptions,
  GmailSendResult,
  GmailWaitForMessageOptions,
  OAuthClientConfig,
  OAuthCredentials,
  ServiceAccountConfig,
  ServiceAccountKeyFile,
} from './types';
