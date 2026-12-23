import { act, fireEvent, render, renderHook, screen } from '@testing-library/react-native';
import { ApiError } from '@dashboard/api';
import { ApprovalCard } from '@/components/ApprovalCard';
import { PricingSourceCard } from '@/components/PricingSourceCard';
import { Composer, type ComposerProps } from '@/components/chat/Composer';
import { TurnView } from '@/components/TurnView';
import { initI18n } from '@/i18n/runtime';
import type { PendingApproval, Turn } from '@/lib/transcript';
import type { MachineApi } from '@/relay/machineApi';
import type { ChatTurn } from '@/state/conversation/useChatTurn';
import type { ConversationRefs, ConversationState } from '@/state/conversation/useConversationState';
import { useSteerRetry } from '@/state/conversation/useSteerRetry';

jest.mock('react-native-keyboard-controller', () => jest.requireActual('react-native-keyboard-controller/jest'));
jest.mock('react-native-safe-area-context', () => jest.requireActual('react-native-safe-area-context/jest/mock').default);

let t: (key: string, values?: object) => string;
beforeAll(async () => {
  const i18n = initI18n('en');
  await i18n.changeLanguage('en');
  t = (key, values) => String(i18n.t(key, values as never));
});

const approval = (fields: Partial<PendingApproval> = {}): PendingApproval => ({
  runId: 'run_1',
  toolCallId: 'tc_1',
  toolName: 'read_file',
  arguments: '{"path":".env"}',
  autoApproveSeconds: 0,
  receivedAt: 0,
  ...fields,
});

describe('ApprovalCard (mux 3.1)', () => {
  it('names the rule that asked and sends the rule-saving answers', async () => {
    const onDecide = jest.fn();
    await render(<ApprovalCard approval={approval({ matchedRule: '#2 ask read_file ".env*" (user)', suggestedPattern: '.env*', rulesSupported: true })} onDecide={onDecide} />);
    expect(screen.getByText('Asked by approval rule #2 ask read_file ".env*" (user)')).toBeTruthy();
    expect(screen.getByText('Always allow read_file')).toBeTruthy();
    await fireEvent.press(screen.getByTestId('approve-always-pattern'));
    expect(onDecide).toHaveBeenCalledWith('always-pattern:.env*');
  });

  it('sends always-tool', async () => {
    const onDecide = jest.fn();
    await render(<ApprovalCard approval={approval({ rulesSupported: true })} onDecide={onDecide} />);
    expect(screen.queryByTestId('approve-always-pattern')).toBeNull();
    await fireEvent.press(screen.getByTestId('approve-always-tool'));
    expect(onDecide).toHaveBeenCalledWith('always-tool');
  });

  it('keeps the 3.0 choices only for an older mux', async () => {
    await render(<ApprovalCard approval={approval()} onDecide={jest.fn()} />);
    expect(screen.queryByTestId('approve-always-tool')).toBeNull();
    expect(screen.getByTestId('approve-always')).toBeTruthy();
  });
});

async function composer(overrides: Partial<ComposerProps> = {}) {
  const props: ComposerProps = {
    online: true,
    input: '',
    onInput: jest.fn(),
    suggestions: [],
    onSuggestion: jest.fn(),
    endpoint: 'local',
    modelState: { state: 'ready' },
    usedPercent: null,
    planMode: false,
    onPlanMode: jest.fn(),
    canAutoApprove: false,
    autoApprove: false,
    onAutoApprove: jest.fn(),
    keyboardShown: false,
    running: false,
    onPickEndpoint: jest.fn(),
    onHistory: jest.fn(),
    onSend: jest.fn(),
    onStop: jest.fn(),
    ...overrides,
  };
  await render(<Composer {...props} />);
  return props;
}

describe('Composer Send now', () => {
  it('shows Send now beside Stop while this screen runs and text is typed', async () => {
    const props = await composer({ running: true, input: 'also tests', onSteer: jest.fn() });
    await fireEvent.press(screen.getByTestId('steer'));
    expect(props.onSteer).toHaveBeenCalled();
    expect(screen.getByTestId('stop')).toBeTruthy();
  });

  it('hides Send now for mirrored runs (no onSteer) and with nothing typed', async () => {
    await composer({ running: true, input: 'x' });
    expect(screen.queryByTestId('steer')).toBeNull();
  });

  it('hides Send now with an empty composer', async () => {
    await composer({ running: true, input: '  ', onSteer: jest.fn() });
    expect(screen.queryByTestId('steer')).toBeNull();
  });
});

describe('TurnView retry and steering', () => {
  it('offers Retry on the prompt it is given', async () => {
    const onRetry = jest.fn();
    await render(<TurnView turn={{ key: 'u', role: 'user', content: 'fix it', tools: [] }} onRetry={onRetry} />);
    await fireEvent.press(screen.getByTestId('retry'));
    expect(onRetry).toHaveBeenCalled();
  });

  it('labels a steering message and offers no Retry without the callback', async () => {
    await render(<TurnView turn={{ key: 'u', role: 'user', content: 'also tests', tools: [], origin: 'steering' }} />);
    expect(screen.getByText('Sent while running')).toBeTruthy();
    expect(screen.queryByTestId('retry')).toBeNull();
  });
});

async function harness(over: Partial<ConversationState> = {}, apiOver: Record<string, unknown> = {}) {
  const state = {
    sessionId: 'ses_1',
    runId: 'run_1',
    busy: true,
    mirroring: false,
    planMode: false,
    queued: [] as string[],
    turns: [{ key: 'm0', role: 'user', content: 'fix it', tools: [] }] as Turn[],
    detail: null,
    setInput: jest.fn(),
    setQueued: jest.fn(),
    setError: jest.fn(),
    ...over,
  } as unknown as ConversationState;
  const turn = { note: jest.fn(), runTurn: jest.fn() } as unknown as ChatTurn;
  const refs = { ownRewindAtRef: { current: 0 } } as unknown as ConversationRefs;
  const api = {
    chat: { steerRun: jest.fn().mockResolvedValue({ runId: 'run_1', steeringId: 's', text: 'x', pending: 1, receivedUtc: '' }) },
    sessions: { retrySession: jest.fn() },
    ...apiOver,
  } as unknown as MachineApi;
  const hook = await renderHook(() => useSteerRetry(state, refs, turn, { api, online: true, t: t as never }));
  return { state, turn, refs, api, hook };
}

describe('useSteerRetry', () => {
  it('steers the running turn and notes it', async () => {
    const h = await harness();
    expect(h.hook.result.current.canSteer).toBe(true);
    await act(() => h.hook.result.current.steer(' also tests '));
    expect((h.api.chat.steerRun as jest.Mock).mock.calls[0]).toEqual(['run_1', { text: 'also tests' }]);
    expect(h.turn.note).toHaveBeenCalledWith(t('mobile.chat.steerSent'));
  });

  it('queues the text when the run finished first (409 RunFinished)', async () => {
    const h = await harness({}, { chat: { steerRun: jest.fn().mockRejectedValue(new ApiError(409, 'Conflict', 'done', null, { detailCode: 'RunFinished' })) } });
    await act(() => h.hook.result.current.steer('later'));
    const update = (h.state.setQueued as jest.Mock).mock.calls[0][0] as (l: string[]) => string[];
    expect(update(['a'])).toEqual(['a', 'later']);
    expect(h.turn.note).toHaveBeenCalledWith(t('mobile.chat.steerQueued'));
  });

  it.each([
    ['SteeringFull', 'mobile.chat.steerFull'],
    ['RunNotSteerable', 'mobile.chat.steerUnavailable'],
  ])('409 %s shows an error and keeps the text', async (code, key) => {
    const h = await harness({}, { chat: { steerRun: jest.fn().mockRejectedValue(new ApiError(409, 'Conflict', 'no', null, { detailCode: code })) } });
    await act(() => h.hook.result.current.steer('keep me'));
    expect(h.turn.note).toHaveBeenCalledWith(t(key));
    expect(h.state.setInput).toHaveBeenLastCalledWith('keep me');
  });

  it('404 reads as a run that cannot take messages', async () => {
    const h = await harness({}, { chat: { steerRun: jest.fn().mockRejectedValue(new ApiError(404, 'NotFound', 'no')) } });
    await act(() => h.hook.result.current.steer('x'));
    expect(h.turn.note).toHaveBeenCalledWith(t('mobile.chat.steerUnavailable'));
  });

  it('sends queued steering as the next prompt once idle', async () => {
    const h = await harness({ busy: false, runId: null, queued: ['a', 'b'] });
    expect(h.state.setQueued).toHaveBeenCalledWith([]);
    expect(h.turn.runTurn).toHaveBeenCalledWith('a\n\nb', { planMode: false });
    expect(h.hook.result.current.canSteer).toBe(false);
  });

  it('retries: shows the rewound transcript with the file note, then streams the prompt', async () => {
    const retrySession = jest.fn().mockResolvedValue({
      sessionId: 'ses_1',
      prompt: 'fix it',
      originalPrompt: 'fix it',
      isRepository: true,
      filesRestored: true,
      filesSkipped: false,
      messages: [{ role: 'system', content: 'sys' }],
    });
    const h = await harness({ busy: false, runId: null }, { sessions: { retrySession } });
    expect(h.hook.result.current.retryKey).toBe('m0');
    await act(() => h.hook.result.current.retry());
    expect(retrySession).toHaveBeenCalledWith('ses_1', {});
    expect(h.refs.ownRewindAtRef.current).toBeGreaterThan(0);
    const [prompt, options] = (h.turn.runTurn as jest.Mock).mock.calls[0];
    expect(prompt).toBe('fix it');
    expect(options.replace.history.map((x: Turn) => x.content)).toEqual(['sys']);
    expect(options.replace.shown.map((x: Turn) => x.content)).toEqual(['sys', t('mobile.chat.retryFiles')]);
  });

  it('retry with a new prompt passes it, and a busy conversation is refused locally', async () => {
    const retrySession = jest.fn().mockResolvedValue({ prompt: 'other', isRepository: true, filesRestored: false, filesSkipped: false, messages: [] });
    const idle = await harness({ busy: false, runId: null }, { sessions: { retrySession } });
    await act(() => idle.hook.result.current.retry('other'));
    expect(retrySession).toHaveBeenCalledWith('ses_1', { prompt: 'other' });
    expect((idle.turn.runTurn as jest.Mock).mock.calls[0][1].replace.shown).toEqual([]);
    const busy = await harness();
    expect(busy.hook.result.current.retryKey).toBeNull();
    await act(() => busy.hook.result.current.retry());
    expect(busy.turn.note).toHaveBeenCalledWith(t('mobile.chat.retryBusy'));
  });

  it('retry on an older mux shows the update-mux message', async () => {
    const h = await harness({ busy: false, runId: null }, { sessions: { retrySession: jest.fn().mockRejectedValue(new ApiError(404, 'NotFound', 'no route')) } });
    await act(() => h.hook.result.current.retry());
    expect(h.turn.note).toHaveBeenCalledWith(t('mobile.common.unsupported'));
  });
});

describe('PricingSourceCard', () => {
  const status = {
    source: 'weathertop',
    displayName: 'Weathertop',
    remote: true,
    usingFallback: false,
    modelCount: 40,
    providerModelCount: 35,
    overrideCount: 2,
    fetchedUtc: '2026-12-20T10:00:00Z',
    stale: true,
    refreshing: false,
    lastError: 'timeout',
  };

  it('shows the source, counts, stale state and last error, and refreshes', async () => {
    const onChanged = jest.fn();
    const refreshPricing = jest.fn().mockResolvedValue({ source: 'weathertop', success: true, skipped: false, message: '', modelCount: 41, warnings: [], fallbackProviders: [] });
    const api = { usage: { getPricingSource: jest.fn().mockResolvedValue(status), refreshPricing, listPricingProviders: jest.fn() } } as unknown as MachineApi;
    await render(<PricingSourceCard api={api} onChanged={onChanged} />);
    expect(await screen.findByText('Weathertop')).toBeTruthy();
    expect(screen.getByText(t('mobile.pricing.counts', { models: 40, provider: 35, overrides: 2 }))).toBeTruthy();
    expect(screen.getByText(t('mobile.pricing.stale'))).toBeTruthy();
    expect(screen.getByText(t('mobile.pricing.lastError', { message: 'timeout' }))).toBeTruthy();
    await fireEvent.press(screen.getByTestId('pricing-refresh'));
    expect(refreshPricing).toHaveBeenCalled();
    expect(await screen.findByText(t('mobile.pricing.refreshed', { count: 41 }))).toBeTruthy();
    expect(onChanged).toHaveBeenCalled();
  });

  it('shows nothing on a mux without price sources', async () => {
    const api = { usage: { getPricingSource: jest.fn().mockRejectedValue(new ApiError(404, 'NotFound', 'no route')) } } as unknown as MachineApi;
    await render(<PricingSourceCard api={api} onChanged={jest.fn()} />);
    await act(async () => undefined);
    expect(screen.queryByTestId('pricing-refresh')).toBeNull();
  });
});
