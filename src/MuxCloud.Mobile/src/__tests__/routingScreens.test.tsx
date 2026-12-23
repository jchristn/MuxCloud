import { act, fireEvent, render, renderHook, screen } from '@testing-library/react-native';
import { ApiError } from '@dashboard/api';
import { TurnView } from '@/components/TurnView';
import { initI18n } from '@/i18n/runtime';
import type { Turn } from '@/lib/transcript';
import type { ChatStreamEvent, ChatStreamOptions } from '@/relay/chatStream';
import { useChatTurn } from '@/state/conversation/useChatTurn';
import { useConversationRefs, useConversationState } from '@/state/conversation/useConversationState';
import { noteTurn } from '@/state/conversation/turns';
import type { MuxWsFrame } from '@/types/mux';

jest.mock('react-native-keyboard-controller', () => jest.requireActual('react-native-keyboard-controller/jest'));
jest.mock('react-native-safe-area-context', () => jest.requireActual('react-native-safe-area-context/jest/mock').default);

const mockGet = jest.fn();
const mockPut = jest.fn();
jest.mock('expo-router', () => ({
  Stack: { Screen: () => null },
  useLocalSearchParams: () => ({ machineId: 'mch_1' }),
}));
const mockApi = { settings: { getRoutingSettings: (...a: unknown[]) => mockGet(...a), putRoutingSettings: (...a: unknown[]) => mockPut(...a) } };
jest.mock('@/state/useMachineApi', () => ({
  useMachineApi: () => mockApi,
}));

let mockStream: ChatStreamOptions | null = null;
jest.mock('@/relay/chatStream', () => ({
  startChatStream: (options: ChatStreamOptions) => {
    mockStream = options;
    return { abort: () => undefined };
  },
}));

// eslint-disable-next-line @typescript-eslint/no-require-imports
const Routing = (require('@/app/(app)/machines/[machineId]/manage/routing') as { default: () => React.JSX.Element }).default;

let t: (key: string, values?: object) => string;
beforeAll(async () => {
  const i18n = initI18n('en');
  await i18n.changeLanguage('en');
  t = (key, values) => String(i18n.t(key, values as never));
});

beforeEach(() => {
  mockGet.mockReset();
  mockPut.mockReset();
  mockStream = null;
});

const settings = (fields: Record<string, unknown> = {}) => ({
  activeProfile: 'frugal',
  profiles: [
    {
      name: 'frugal',
      rules: [
        { name: 'cheap compaction', when: { callKind: 'compaction' }, endpoint: 'haiku' },
        { endpoint: 'sonnet' },
      ],
    },
  ],
  endpoints: ['sonnet', 'haiku'],
  callKinds: ['main', 'compaction', 'summary', 'title'],
  limits: { maxRunUsd: 2.5, maxDailyUsd: null },
  spendTodayUsd: 1.42,
  warnings: ['Profile frugal: rule 3 is never reached.'],
  ...fields,
});

const flush = async () => {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
  });
};

describe('Model routing screen', () => {
  it("shows today's spend, the caps, the warnings, and the rules in order", async () => {
    mockGet.mockResolvedValue(settings());
    await render(<Routing />);
    await flush();
    expect(screen.getByText('Spent today: $1.42. Spend caps: $2.50 per run, none per day (change them in Settings, limits).')).toBeTruthy();
    expect(screen.getByText('Profile frugal: rule 3 is never reached.')).toBeTruthy();
    expect(screen.getByText('cheap compaction: callKind=compaction')).toBeTruthy();
    expect(screen.getByText('rule 2: every call')).toBeTruthy();
  });

  it('saves an added rule and the active profile with one PUT, then reloads', async () => {
    mockGet.mockResolvedValue(settings());
    mockPut.mockResolvedValue(settings());
    await render(<Routing />);
    await flush();
    await fireEvent.press(screen.getByText('Add rule'));
    await fireEvent.press(screen.getAllByText('Off')[0]);
    await fireEvent.press(screen.getByText('Save'));
    await flush();
    expect(mockPut).toHaveBeenCalledTimes(1);
    expect(mockPut.mock.calls[0][0]).toEqual({
      activeProfile: null,
      profiles: [
        {
          name: 'frugal',
          description: null,
          rules: [{ name: 'cheap compaction', when: { callKind: 'compaction' }, endpoint: 'haiku' }, { endpoint: 'sonnet' }, { endpoint: 'sonnet' }],
        },
      ],
    });
    expect(mockGet).toHaveBeenCalledTimes(2);
    expect(screen.getByText('Saved.')).toBeTruthy();
  });

  it('blocks saving while a rule is invalid', async () => {
    mockGet.mockResolvedValue(settings({ endpoints: [] , profiles: [{ name: 'p', rules: [] }], activeProfile: null }));
    await render(<Routing />);
    await flush();
    expect(screen.getByText("No rules yet. Calls use the run's own endpoint.")).toBeTruthy();
    await fireEvent.press(screen.getByText('Add rule'));
    expect(screen.getByText('Choose an endpoint.')).toBeTruthy();
    expect(screen.getByText('No endpoints configured')).toBeTruthy();
    await fireEvent.press(screen.getByText('Save'));
    expect(mockPut).not.toHaveBeenCalled();
  });

  it('adds and deletes a profile, turning routing off when the active one goes', async () => {
    mockGet.mockResolvedValue(settings());
    mockPut.mockResolvedValue(settings());
    await render(<Routing />);
    await flush();
    await fireEvent.press(screen.getByText('Add profile'));
    expect(screen.getByText('Rules of profile 2')).toBeTruthy();
    // The second 'frugal' chip is the Editing picker (the first is Active profile).
    await fireEvent.press(screen.getAllByText('frugal')[1]);
    await fireEvent.press(screen.getAllByText('Delete profile')[0]);
    await fireEvent.press(screen.getByText('Save'));
    await flush();
    const body = mockPut.mock.calls.at(-1)?.[0] as { activeProfile: string | null; profiles: { name: string }[] };
    expect(body.profiles.map((p) => p.name)).toEqual(['profile 2']);
    expect(body.activeProfile).toBeNull();
  });

  it('shows the update-mux notice on a machine without the route (mux 3.0)', async () => {
    mockGet.mockRejectedValue(new ApiError(404, 'NotFound', 'Not found'));
    await render(<Routing />);
    await flush();
    expect(screen.getByText(t('mobile.common.unsupported'))).toBeTruthy();
    expect(screen.queryByText('Add profile')).toBeNull();
  });

  it('shows an empty state with no profiles', async () => {
    mockGet.mockResolvedValue(settings({ profiles: [], activeProfile: null, warnings: [] }));
    await render(<Routing />);
    await flush();
    expect(screen.getByText('No routing profiles yet. Add one to start routing calls.')).toBeTruthy();
  });
});

const run = (o: Record<string, unknown>): ChatStreamEvent => ({ type: 'run_frame', frame: { contractVersion: 1, runId: 'run_1', ...o } as unknown as MuxWsFrame });

function chatHook() {
  const api = { runs: { getRun: jest.fn(async () => ({})), cancelRun: jest.fn(async () => undefined) }, chat: {}, answerQuestion: jest.fn() };
  const auth = { client: {}, getAccessToken: async () => 'tok', refresh: async () => false };
  return renderHook(() => {
    const s = useConversationState(null, 'sonnet', '/w');
    const refs = useConversationRefs();
    const turn = useChatTurn(s, refs, { auth: auth as never, api: api as never, machineId: 'mch_1', workingDirectory: '/w', refreshCheckpoint: () => undefined, t: t as never });
    return { s, turn };
  });
}

const notes = (turns: Turn[]) => turns.filter((x) => x.role === 'system').map((x) => [x.content, !!x.error]);

describe('chat turn routing and spend notices', () => {
  it('adds route notices, keeps one spend line up to date, warns about unpriced models, and explains a cap stop', async () => {
    const { result } = await chatHook();
    await act(async () => result.current.turn.runTurn('hi', { planMode: false }));
    const emit = (e: ChatStreamEvent) => act(async () => mockStream!.onEvent(e));
    await emit(run({ eventType: 'route_selected', profile: 'frugal', rule: 'catch-all', endpointName: 'sonnet', model: 'claude-sonnet', callKind: 'main' }));
    await emit(run({ eventType: 'spend_status', runUsd: 1, todayUsd: 5, maxRunUsd: 2.5, unpricedModel: 'local' }));
    await emit(run({ eventType: 'spend_status', runUsd: 2.6, todayUsd: 6.6, maxRunUsd: 2.5 }));
    await emit(run({ eventType: 'error', code: 'spend_cap_reached', errorCode: 'spend_cap_reached', message: 'This run has spent $2.60, reaching the per-run spend cap of $2.50 (limits.maxRunUsd).' }));
    expect(notes(result.current.s.turns)).toEqual([
      ['Routing: profile frugal, rule catch-all: sonnet (claude-sonnet)', false],
      ['No price for local: its calls count as $0 toward spend caps. Add it to pricing.json or change the pricing source.', true],
      ['Spent $2.60 this run (cap $2.50), $6.60 today (cap none)', false],
      ['Stopped: this run spent $2.60, reaching its spend cap of $2.50.', true],
    ]);
    // mux 3.1 ends the stream with the cap's own terminal error: it must not repeat under the stop line.
    await emit({ type: 'error', code: 'spend_cap_reached', message: 'This run has spent $2.60, reaching the per-run spend cap of $2.50 (limits.maxRunUsd).' });
    const assistant = result.current.s.turns.filter((x) => x.role === 'assistant');
    expect(assistant.some((x) => x.content.includes('per-run spend cap'))).toBe(false);
    expect(assistant.every((x) => !x.pending)).toBe(true);
  });

  it('still shows a terminal error that no cap stop explained', async () => {
    const { result } = await chatHook();
    await act(async () => result.current.turn.runTurn('hi', { planMode: false }));
    await act(async () => mockStream!.onEvent({ type: 'error', code: 'UpstreamError', message: 'The model backend failed: connection refused' }));
    expect(result.current.s.turns.some((x) => x.role === 'assistant' && !!x.error && x.content.includes('connection refused'))).toBe(true);
  });

  it('shows no spend line when no cap is set (only the unpriced warning)', async () => {
    const { result } = await chatHook();
    await act(async () => result.current.turn.runTurn('hi', { planMode: false }));
    await act(async () => mockStream!.onEvent(run({ eventType: 'spend_status', runUsd: 1, todayUsd: 1, unpricedModel: 'local' })));
    expect(notes(result.current.s.turns)).toEqual([['No price for local: its calls count as $0 toward spend caps. Add it to pricing.json or change the pricing source.', true]]);
  });

  it('marks a route warning', async () => {
    const { result } = await chatHook();
    await act(async () => result.current.turn.runTurn('hi', { planMode: false }));
    await act(async () => mockStream!.onEvent(run({ eventType: 'route_selected', profile: 'p', rule: 'r', endpointName: 'e', model: 'm', warning: 'gone is not configured' })));
    expect(notes(result.current.s.turns)).toEqual([['Routing: profile p, rule r: e (m) Warning: gone is not configured', true]]);
  });
});

describe('system notes', () => {
  it('renders a warning note in the danger color and a plain note without it', async () => {
    await render(<TurnView turn={noteTurn('Stopped at a spend cap', true)} />);
    const style = [screen.getByText('Stopped at a spend cap').props.style].flat(5).reduce((a, b) => ({ ...a, ...b }), {}) as { color?: string };
    await render(<TurnView turn={noteTurn('plain')} />);
    const plain = [screen.getByText('plain').props.style].flat(5).reduce((a, b) => ({ ...a, ...b }), {}) as { color?: string };
    expect(style.color).toBeDefined();
    expect(style.color).not.toEqual(plain.color);
  });
});
