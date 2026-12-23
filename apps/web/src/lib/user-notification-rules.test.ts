import { describe, expect, it } from 'vitest';

import {
  hasErrors,
  notificationStatusBadge,
  notificationStatusLabelKey,
  notificationTypeLabelKey,
  sendUnavailableReason,
  validateEmailDraft,
  validateSmsDraft,
} from './user-notification-rules';

const both = { email: true, sms: true };

describe('sendUnavailableReason', () => {
  const user = { email: 'ola@example.com', phoneNumber: '+4790000000' };

  it('allows both channels when the user has contact details and the org can send', () => {
    expect(sendUnavailableReason('email', user, both)).toBeNull();
    expect(sendUnavailableReason('sms', user, both)).toBeNull();
  });

  it('names missing contact details before capabilities', () => {
    const none = { email: '  ', phoneNumber: null };
    expect(sendUnavailableReason('email', none, null)).toBe('noEmail');
    expect(sendUnavailableReason('sms', none, { email: false, sms: false })).toBe('noPhone');
  });

  it('names a channel the organization lacks', () => {
    expect(sendUnavailableReason('email', user, { email: false, sms: true })).toBe(
      'noEmailCapability'
    );
    expect(sendUnavailableReason('sms', user, { email: true, sms: false })).toBe('noSmsCapability');
  });

  it('holds back when capabilities could not be loaded', () => {
    expect(sendUnavailableReason('sms', user, null)).toBe('capabilitiesUnknown');
  });
});

describe('draft validation', () => {
  it('requires a subject of 3 and a body of 10 characters, ignoring whitespace', () => {
    expect(validateEmailDraft({ subject: ' ab ', body: '   short   ' })).toEqual({
      subject: 'subjectTooShort',
      body: 'bodyTooShort',
    });
    expect(validateEmailDraft({ subject: 'Hei', body: 'Ti tegn ok' })).toEqual({});
  });

  it('requires an SMS of 10 characters', () => {
    expect(validateSmsDraft('for kort')).toEqual({ message: 'messageTooShort' });
    expect(hasErrors(validateSmsDraft('Lang nok melding'))).toBe(false);
  });
});

describe('status and type mapping', () => {
  it.each([
    ['Sent', 'success', 'status.sent'],
    ['Failed', 'error', 'status.failed'],
    ['Queued', 'info', 'status.queued'],
    [undefined, 'neutral', 'status.unknown'],
  ] as const)('%s → %s', (status, badge, key) => {
    expect(notificationStatusBadge(status)).toBe(badge);
    expect(notificationStatusLabelKey(status)).toBe(key);
  });

  it('labels SMS and e-mail', () => {
    expect(notificationTypeLabelKey('Sms')).toBe('type.sms');
    expect(notificationTypeLabelKey('Email')).toBe('type.email');
  });
});
