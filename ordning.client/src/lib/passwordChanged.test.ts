import { describe, expect, it } from 'vitest';
import { passwordChangedMessage } from './passwordChanged';

describe('passwordChangedMessage', () => {
  it('says only that the other sessions are signed out when there are no passkeys', () => {
    expect(passwordChangedMessage([])).toBe('Password updated, and you are signed out everywhere else.');
  });

  it('names the one passkey that still signs in, and where to remove it', () => {
    expect(passwordChangedMessage(['Safari on iPhone'])).toBe(
      'Password updated, and you are signed out everywhere else. Your passkey "Safari on iPhone" still signs you in: remove it under Passkeys if it is not yours.',
    );
  });

  it('still points to the passkeys when they could not be read', () => {
    expect(passwordChangedMessage(null)).toBe(
      'Password updated, and you are signed out everywhere else. Any passkey of yours still signs you in: check them under Passkeys.',
    );
  });

  it('names every passkey that still signs in', () => {
    expect(passwordChangedMessage(['Safari on iPhone', 'Chrome on Mac', 'Work laptop'])).toBe(
      'Password updated, and you are signed out everywhere else. Your passkeys "Safari on iPhone", "Chrome on Mac" and "Work laptop" still sign you in: remove any that is not yours under Passkeys.',
    );
  });
});
