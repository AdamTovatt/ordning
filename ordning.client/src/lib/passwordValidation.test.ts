import { describe, expect, it } from 'vitest';
import { PASSWORD_MAXIMUM_BYTES, passwordProblem } from './passwordValidation';

describe('passwordProblem', () => {
  it.each(['', '        ', '1234567'])('refuses %j as too short', (password) => {
    expect(passwordProblem(password)).toBe('A password must be at least 8 characters long.');
  });

  it('takes eight characters', () => {
    expect(passwordProblem('12345678')).toBeNull();
  });

  it('counts UTF-8 bytes against the most the server hashes', () => {
    // 'é' is two bytes in UTF-8.
    expect(passwordProblem('é'.repeat(PASSWORD_MAXIMUM_BYTES / 2))).toBeNull();
    expect(passwordProblem('é'.repeat(PASSWORD_MAXIMUM_BYTES / 2 + 1))).toBe('A password must be at most 1024 bytes long in UTF-8.');
  });
});
