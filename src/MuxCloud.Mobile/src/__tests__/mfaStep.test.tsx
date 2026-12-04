import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { MfaStep } from '@/components/auth/MfaStep';
import { TenantStep } from '@/components/auth/TenantStep';
import { initI18n } from '@/i18n/runtime';

jest.mock('react-native-keyboard-controller', () => jest.requireActual('react-native-keyboard-controller/jest'));
jest.mock('react-native-safe-area-context', () => jest.requireActual('react-native-safe-area-context/jest/mock').default);

beforeEach(async () => {
  await initI18n('en').changeLanguage('en');
});

describe('MfaStep', () => {
  it('refuses a malformed code and sends an authenticator code', async () => {
    const onSubmit = jest.fn(async () => undefined);
    await render(<MfaStep onSubmit={onSubmit} onCancel={() => undefined} />);
    await fireEvent.changeText(screen.getByTestId('mfa-code'), '12');
    await fireEvent.press(screen.getByTestId('mfa-verify'));
    expect(screen.getByText('Enter a 6-digit code or a recovery code.')).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
    await fireEvent.changeText(screen.getByTestId('mfa-code'), ' 123456 ');
    await fireEvent.press(screen.getByTestId('mfa-verify'));
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith('123456'));
  });

  it('accepts a recovery code and shows a rejected code as an error', async () => {
    const onSubmit = jest.fn(async () => {
      throw new Error('That code is not valid.');
    });
    await render(<MfaStep onSubmit={onSubmit} onCancel={() => undefined} />);
    await fireEvent.changeText(screen.getByTestId('mfa-code'), 'abcde-12345');
    await fireEvent.press(screen.getByTestId('mfa-verify'));
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith('abcde-12345'));
    expect(await screen.findByText('That code is not valid.')).toBeTruthy();
  });

  it('starts over', async () => {
    const onCancel = jest.fn();
    await render(<MfaStep onSubmit={async () => undefined} onCancel={onCancel} />);
    await fireEvent.press(screen.getByText('Start over'));
    expect(onCancel).toHaveBeenCalled();
  });
});

describe('TenantStep', () => {
  it('lists the tenants and picks one', async () => {
    const onSelect = jest.fn(async () => undefined);
    const tenants = [
      { tenantId: 'ten_1', name: 'Mine', role: 'owner', isPersonal: true, joinedUtc: '' },
      { tenantId: 'ten_2', name: 'Lab', role: 'member', isPersonal: false, joinedUtc: '' },
    ];
    await render(<TenantStep tenants={tenants} onSelect={onSelect} onCancel={() => undefined} />);
    expect(screen.getByText('Personal')).toBeTruthy();
    await fireEvent.press(screen.getByText('Lab'));
    await waitFor(() => expect(onSelect).toHaveBeenCalledWith('ten_2'));
  });
});
