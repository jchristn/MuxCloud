import { fireEvent, render, screen } from '@testing-library/react-native';
import * as Linking from 'expo-linking';
import type { Machine } from '@dashboard/types';
import { UpgradeRequired } from '@/components/auth/UpgradeRequired';
import { MachineRow } from '@/components/MachineRow';
import { MachineUpdateNotice } from '@/components/MachineUpdateNotice';
import { initI18n } from '@/i18n/runtime';

jest.mock('react-native-keyboard-controller', () => jest.requireActual('react-native-keyboard-controller/jest'));
jest.mock('react-native-safe-area-context', () => jest.requireActual('react-native-safe-area-context/jest/mock').default);
jest.mock('expo-linking', () => ({ openURL: jest.fn(async () => true) }));

const machine = (muxVersion: string): Machine => ({
  id: 'mch_1',
  name: 'studio',
  muxVersion,
  online: false,
  activeRuns: 0,
  awaitingApproval: 0,
  remoteToolApproval: true,
  revoked: false,
  createdUtc: '2026-01-01T00:00:00Z',
});

beforeEach(async () => {
  await initI18n('en').changeLanguage('en');
});

describe('update required screen (426)', () => {
  it('shows the notice with the server message and opens the store', async () => {
    await render(<UpgradeRequired message="Mobile 2.0 is retired." />);
    expect(screen.getByText('Update the Mux app')).toBeTruthy();
    expect(screen.getByText('Server message: Mobile 2.0 is retired.')).toBeTruthy();
    await fireEvent.press(screen.getByTestId('open-store'));
    expect(Linking.openURL).toHaveBeenCalledWith('https://apps.apple.com/app/id6837555331');
  });

  it('is localized', async () => {
    await initI18n('de').changeLanguage('de');
    await render(<UpgradeRequired message={null} />);
    expect(screen.getByText('Mux-App aktualisieren')).toBeTruthy();
    expect(screen.queryByText(/Meldung des Servers/)).toBeNull();
  });
});

describe('machine update notice (D9)', () => {
  it('tells the user to update mux on a 2.x machine', async () => {
    await render(<MachineUpdateNotice machine={machine('2.1.0')} />);
    expect(screen.getByTestId('machine-update-notice')).toBeTruthy();
    expect(screen.getByText(/This machine runs mux 2\.1\.0\./)).toBeTruthy();
  });

  it('renders nothing for a 3.0 machine', async () => {
    await render(<MachineUpdateNotice machine={machine('3.0.0')} />);
    expect(screen.queryByTestId('machine-update-notice')).toBeNull();
  });

  it('badges the machine row', async () => {
    await render(<MachineRow machine={machine('2.0.0')} onPress={() => undefined} />);
    expect(screen.getByText('Update mux')).toBeTruthy();
    await render(<MachineRow machine={machine('3.0.0')} onPress={() => undefined} />);
    expect(screen.queryByText('Update mux')).toBeNull();
  });
});
