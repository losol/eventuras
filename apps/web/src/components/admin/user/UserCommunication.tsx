'use client';

import { type FormEvent, useEffect, useId, useState } from 'react';
import { useLocale, useTranslations } from 'next-intl';

import { formatDate } from '@eventuras/core/datetime';
import { Logger } from '@eventuras/logger';
import { MarkdownField } from '@eventuras/markdown';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Loading } from '@eventuras/ratio-ui/core/Loading';
import { Panel } from '@eventuras/ratio-ui/core/Panel';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { SmsField, TextField } from '@eventuras/ratio-ui/forms';
import { AlertDialog } from '@eventuras/ratio-ui/layout/Dialog';
import { useToast } from '@eventuras/ratio-ui/toast';

import type {
  NotificationCapabilitiesDto,
  UserDto,
  UserNotificationDto,
} from '@/lib/eventuras-sdk';
import {
  EMAIL_BODY_MIN,
  EMAIL_SUBJECT_MIN,
  type EmailDraftErrors,
  hasErrors,
  type NotificationChannel,
  notificationStatusBadge,
  notificationStatusLabelKey,
  notificationTypeLabelKey,
  sendUnavailableReason,
  SMS_MAX_SEGMENTS,
  SMS_MESSAGE_MIN,
  type SmsDraftErrors,
  validateEmailDraft,
  validateSmsDraft,
} from '@/lib/user-notification-rules';

import { getUserNotifications, sendEmailToUser, sendSmsToUser } from './userActions';

const logger = Logger.create({
  namespace: 'web:admin:users',
  context: { component: 'UserCommunication' },
});

const NAMESPACE = 'admin.users.drawer.communication';

/** The outcome of the last send, shown above the history once the compose view closes. */
export interface SendResult {
  channel: NotificationChannel;
  message: string;
}

/** Send buttons, the last result, and the latest e-mails and SMS sent to the user. */
export function CommunicationSection({
  user,
  capabilities,
  lastResult,
  onCompose,
}: Readonly<{
  user: UserDto;
  capabilities: NotificationCapabilitiesDto | null;
  lastResult: SendResult | null;
  onCompose: (channel: NotificationChannel) => void;
}>) {
  const t = useTranslations(NAMESPACE);

  return (
    <section className="space-y-3">
      <Heading as="h4" marginBottom="xs">
        {t('title')}
      </Heading>
      <div className="flex flex-wrap items-start gap-3">
        <SendButton channel="email" user={user} capabilities={capabilities} onCompose={onCompose} />
        <SendButton channel="sms" user={user} capabilities={capabilities} onCompose={onCompose} />
      </div>
      {lastResult && (
        <output className="block">
          <Panel status="success">{lastResult.message}</Panel>
        </output>
      )}
      {user.id && <NotificationHistory userId={user.id} />}
    </section>
  );
}

function SendButton({
  channel,
  user,
  capabilities,
  onCompose,
}: Readonly<{
  channel: NotificationChannel;
  user: UserDto;
  capabilities: NotificationCapabilitiesDto | null;
  onCompose: (channel: NotificationChannel) => void;
}>) {
  const t = useTranslations(NAMESPACE);
  const reasonId = useId();
  const reason = sendUnavailableReason(channel, user, capabilities);

  return (
    <div className="flex flex-col gap-1">
      <Button
        variant="outline"
        isDisabled={reason !== null}
        aria-describedby={reason ? reasonId : undefined}
        onPress={() => onCompose(channel)}
      >
        {t(channel === 'email' ? 'sendEmail' : 'sendSms')}
      </Button>
      {reason && (
        <Text id={reasonId} size="sm" variant="muted">
          {t(`unavailable.${reason}`)}
        </Text>
      )}
    </div>
  );
}

const notCancelled = () => false;

function NotificationHistory({ userId }: Readonly<{ userId: string }>) {
  const t = useTranslations(NAMESPACE);
  const [items, setItems] = useState<UserNotificationDto[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(0);
  const [loading, setLoading] = useState(true);
  const [failed, setFailed] = useState(false);

  // Callers set loading first; the first load starts with loading already true.
  const load = async (nextPage: number, isCancelled: () => boolean = notCancelled) => {
    try {
      const result = await getUserNotifications(userId, nextPage);
      if (isCancelled()) return;
      if (result.success) {
        setItems(previous =>
          nextPage === 1 ? result.data.items : [...previous, ...result.data.items]
        );
        setTotal(result.data.total);
        setPage(nextPage);
        setFailed(false);
      } else {
        logger.warn(
          { userId, page: nextPage, error: result.error },
          'Failed to load notifications'
        );
        setFailed(true);
      }
    } catch (error) {
      logger.error({ userId, page: nextPage, error }, 'Unexpected error loading notifications');
      if (!isCancelled()) setFailed(true);
    } finally {
      if (!isCancelled()) setLoading(false);
    }
  };

  // Mounted fresh for each user and after each send, so this is the refresh.
  useEffect(() => {
    let cancelled = false;
    void (async () => {
      await load(1, () => cancelled);
    })();
    return () => {
      cancelled = true;
    };
    // load is recreated each render; userId is what matters.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [userId]);

  if (failed && items.length === 0) {
    return <Panel status="warning">{t('errors.historyFailed')}</Panel>;
  }
  if (loading && items.length === 0) return <Loading />;
  if (items.length === 0) return <Text>{t('empty')}</Text>;

  return (
    <div className="space-y-2">
      <ul className="space-y-2">
        {items.map(item => (
          <NotificationRow key={item.notificationId ?? item.notificationUuid} item={item} />
        ))}
      </ul>
      {failed && <Text color="error">{t('errors.historyFailed')}</Text>}
      {items.length < total && (
        <Button
          variant="text"
          size="sm"
          loading={loading}
          onPress={() => {
            setLoading(true);
            void load(page + 1);
          }}
        >
          {t('showMore')}
        </Button>
      )}
    </div>
  );
}

function NotificationRow({ item }: Readonly<{ item: UserNotificationDto }>) {
  const t = useTranslations(NAMESPACE);
  const locale = useLocale();
  const when = item.sent ?? item.created;

  return (
    <li className="flex flex-wrap items-center justify-between gap-2">
      <span className="min-w-0 break-words">
        <span className="flex flex-wrap items-center gap-2">
          <Badge variant="subtle">{t(notificationTypeLabelKey(item.type))}</Badge>
          <span className="font-medium">{item.summary}</span>
        </span>
        <span className="block text-sm">
          {[
            when && formatDate(when, { locale, showTime: true }),
            item.sentByName && t('sentBy', { name: item.sentByName }),
          ]
            .filter(Boolean)
            .join(' · ')}
        </span>
      </span>
      <Badge variant="subtle" status={notificationStatusBadge(item.status)}>
        {t(notificationStatusLabelKey(item.status))}
      </Badge>
    </li>
  );
}

/** Name and address, read-only, so the admin sees who gets it before writing. */
function Recipient({ name, address }: Readonly<{ name?: string | null; address?: string | null }>) {
  const t = useTranslations(NAMESPACE);
  return (
    <Text>
      <span className="font-medium">{t('compose.to')}:</span>{' '}
      {[name, address].filter(Boolean).join(' · ')}
    </Text>
  );
}

function ComposeHeader({ title, onBack }: Readonly<{ title: string; onBack: () => void }>) {
  const t = useTranslations(NAMESPACE);
  return (
    <div className="flex flex-wrap items-center justify-between gap-2">
      <Heading as="h4">{title}</Heading>
      <Button variant="text" size="sm" onPress={onBack}>
        {t('compose.back')}
      </Button>
    </div>
  );
}

function SendError({ message }: Readonly<{ message: string | null }>) {
  return message ? <Panel status="error">{message}</Panel> : null;
}

export function ComposeEmail({
  user,
  onCancel,
  onSent,
}: Readonly<{ user: UserDto; onCancel: () => void; onSent: (result: SendResult) => void }>) {
  const t = useTranslations(NAMESPACE);
  const toast = useToast();
  const [subject, setSubject] = useState('');
  const [body, setBody] = useState('');
  const [errors, setErrors] = useState<EmailDraftErrors>({});
  const [sendError, setSendError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const found = validateEmailDraft({ subject, body });
    setErrors(found);
    if (hasErrors(found) || !user.id) return;

    setSending(true);
    setSendError(null);
    const result = await sendEmailToUser(user.id, { subject, bodyMarkdown: body });
    setSending(false);
    if (!result.success) {
      setSendError(result.error.message);
      toast.error(result.error.message);
      return;
    }
    const message = result.message ?? t('emailSent');
    toast.success(message);
    onSent({ channel: 'email', message });
  };

  return (
    <form noValidate onSubmit={handleSubmit} className="space-y-4">
      <ComposeHeader title={t('compose.emailTitle')} onBack={onCancel} />
      <Recipient name={user.name} address={user.email} />
      <TextField
        name="subject"
        label={t('compose.subject')}
        value={subject}
        onChange={event => setSubject(event.target.value)}
        required
        autoFocus
        errorMessage={errors.subject && t(`errors.${errors.subject}`, { min: EMAIL_SUBJECT_MIN })}
      />
      <MarkdownField
        name="bodyMarkdown"
        label={t('compose.body')}
        value={body}
        onChange={event => setBody(event.target.value)}
        required
        labels={{
          write: t('compose.write'),
          preview: t('compose.preview'),
          emptyPreview: t('compose.emptyPreview'),
        }}
        errorMessage={errors.body && t(`errors.${errors.body}`, { min: EMAIL_BODY_MIN })}
      />
      <SendError message={sendError} />
      <div className="flex flex-wrap gap-2">
        <Button type="submit" loading={sending} isDisabled={sending}>
          {t('compose.send')}
        </Button>
        <Button variant="outline" onPress={onCancel} isDisabled={sending}>
          {t('compose.cancel')}
        </Button>
      </div>
    </form>
  );
}

export function ComposeSms({
  user,
  onCancel,
  onSent,
}: Readonly<{ user: UserDto; onCancel: () => void; onSent: (result: SendResult) => void }>) {
  const t = useTranslations(NAMESPACE);
  const toast = useToast();
  const [message, setMessage] = useState('');
  const [errors, setErrors] = useState<SmsDraftErrors>({});
  const [confirming, setConfirming] = useState(false);
  const [sendError, setSendError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const found = validateSmsDraft(message);
    setErrors(found);
    if (!hasErrors(found)) setConfirming(true);
  };

  const send = async () => {
    if (!user.id) return;
    setSending(true);
    setSendError(null);
    const result = await sendSmsToUser(user.id, message);
    setSending(false);
    setConfirming(false);
    if (!result.success) {
      setSendError(result.error.message);
      toast.error(result.error.message);
      return;
    }
    const sent = result.message ?? t('smsSent');
    toast.success(sent);
    onSent({ channel: 'sms', message: sent });
  };

  return (
    <>
      <form noValidate onSubmit={handleSubmit} className="space-y-4">
        <ComposeHeader title={t('compose.smsTitle')} onBack={onCancel} />
        <Recipient name={user.name} address={user.phoneNumber} />
        <SmsField
          name="message"
          label={t('compose.message')}
          value={message}
          onChange={event => setMessage(event.target.value)}
          required
          autoFocus
          maxSegments={SMS_MAX_SEGMENTS}
          labels={{
            count: ({ characters, segments }) => t('compose.smsCount', { characters, segments }),
            segments: ({ segments }) => t('compose.smsSegments', { segments }),
            overLimit: (_info, max) => t('compose.smsOverLimit', { max }),
          }}
          errorMessage={errors.message && t(`errors.${errors.message}`, { min: SMS_MESSAGE_MIN })}
        />
        <SendError message={sendError} />
        <div className="flex flex-wrap gap-2">
          <Button type="submit" loading={sending} isDisabled={sending}>
            {t('compose.send')}
          </Button>
          <Button variant="outline" onPress={onCancel} isDisabled={sending}>
            {t('compose.cancel')}
          </Button>
        </div>
      </form>
      <AlertDialog
        isOpen={confirming}
        onClose={() => setConfirming(false)}
        variant="confirmation"
        title={t('compose.confirmTitle', { name: user.name || user.phoneNumber || '' })}
        primaryActionLabel={t('compose.confirmSend')}
        cancelLabel={t('compose.cancel')}
        isPrimaryActionDisabled={sending}
        onPrimaryAction={send}
      >
        {t('compose.confirmBody', { phone: user.phoneNumber ?? '' })}
      </AlertDialog>
    </>
  );
}
