import { fireEvent, render, screen } from '@testing-library/react-native';
import { Composer, type ComposerProps } from '@/components/chat/Composer';
import { ConversationHeader } from '@/components/chat/ConversationHeader';
import { EmptyConversation } from '@/components/chat/EmptyConversation';
import { EndpointSheet } from '@/components/chat/EndpointSheet';
import { PlanCard } from '@/components/chat/PlanCard';
import { QuestionBanner } from '@/components/chat/QuestionBanner';
import { initI18n } from '@/i18n/runtime';
import type { MuxEndpoint } from '@/types/mux';

jest.mock('react-native-keyboard-controller', () => jest.requireActual('react-native-keyboard-controller/jest'));
jest.mock('react-native-safe-area-context', () => jest.requireActual('react-native-safe-area-context/jest/mock').default);

beforeAll(async () => {
  const i18n = initI18n('en');
  await i18n.changeLanguage('en');
});

function composer(overrides: Partial<ComposerProps> = {}) {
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
  return props;
}

describe('chat composer', () => {
  it('sends typed text, and offers Stop instead of Send while a run is in progress', async () => {
    const props = composer({ input: 'hello' });
    const view = await render(<Composer {...props} />);
    await fireEvent.press(screen.getByTestId('send'));
    expect(props.onSend).toHaveBeenCalledTimes(1);
    expect(screen.queryByTestId('stop')).toBeNull();
    await view.rerender(<Composer {...props} running />);
    await fireEvent.press(screen.getByTestId('stop'));
    expect(props.onStop).toHaveBeenCalledTimes(1);
    expect(screen.queryByTestId('send')).toBeNull();
  });

  it('shows auto-approve only when the machine allows it, and toggles plan mode', async () => {
    const props = composer();
    const view = await render(<Composer {...props} />);
    expect(screen.queryByTestId('auto-approve')).toBeNull();
    await fireEvent.press(screen.getByTestId('plan-mode'));
    expect(props.onPlanMode).toHaveBeenCalledWith(true);
    await view.rerender(<Composer {...props} canAutoApprove />);
    await fireEvent.press(screen.getByTestId('auto-approve'));
    expect(props.onAutoApprove).toHaveBeenCalledWith(true);
  });

  it('lists suggestions, reports an unreachable model, and shows the context use', async () => {
    const props = composer({
      suggestions: [{ label: '/compact', insert: '/compact ' }],
      modelState: { state: 'unreachable', error: 'connection refused' },
      usedPercent: 82,
    });
    await render(<Composer {...props} />);
    await fireEvent.press(screen.getByText('/compact'));
    expect(props.onSuggestion).toHaveBeenCalledWith({ label: '/compact', insert: '/compact ' });
    expect(screen.getByText(/connection refused/)).toBeTruthy();
    expect(screen.getByText(/82/)).toBeTruthy();
  });

  it('disables Send while the machine is offline', async () => {
    const props = composer({ online: false, input: 'hello' });
    await render(<Composer {...props} />);
    expect(screen.getByTestId('send').props.accessibilityState).toMatchObject({ disabled: true });
  });
});

describe('plan card', () => {
  const plan = { text: 'Step 1. Step 2.', executionPrompt: 'Execute the plan.' };

  it('runs the plan, with auto-approve when offered', async () => {
    const onRun = jest.fn();
    await render(<PlanCard plan={plan} canAutoApprove feedback={null} onFeedbackChange={jest.fn()} onRun={onRun} />);
    expect(screen.getByText('Step 1. Step 2.')).toBeTruthy();
    await fireEvent.press(screen.getByText('Run this plan'));
    await fireEvent.press(screen.getByText('Run and auto-accept edits'));
    expect(onRun.mock.calls).toEqual([
      ['Execute the plan.', { planMode: false }],
      ['Execute the plan.', { planMode: false, autoApprove: true }],
    ]);
  });

  it('sends feedback to keep planning', async () => {
    const onRun = jest.fn();
    const onFeedbackChange = jest.fn();
    await render(<PlanCard plan={plan} canAutoApprove={false} feedback=" more tests " onFeedbackChange={onFeedbackChange} onRun={onRun} />);
    expect(screen.queryByText('Run and auto-accept edits')).toBeNull();
    await fireEvent.press(screen.getByText('Send feedback'));
    expect(onFeedbackChange).toHaveBeenCalledWith(null);
    expect(onRun).toHaveBeenCalledWith('more tests', { planMode: true });
  });
});

describe('conversation chrome', () => {
  it('offers Undo and Redo only in a repository, enabled by the checkpoint', async () => {
    const onUndo = jest.fn();
    const props = { title: 'Fix the build', machineName: 'mac', folder: '/src/app', online: true, sessionId: 'ses_1', busy: false, onUndo, onRedo: jest.fn(), onStats: jest.fn(), onInstructions: jest.fn() };
    const view = await render(<ConversationHeader {...props} checkpoint={null} />);
    expect(screen.getByText('Fix the build')).toBeTruthy();
    expect(screen.queryByText('Undo')).toBeNull();
    await view.rerender(<ConversationHeader {...props} checkpoint={{ isRepository: true, canUndo: true, canRedo: false } as never} />);
    await fireEvent.press(screen.getByText('Undo'));
    expect(onUndo).toHaveBeenCalledTimes(1);
    expect(screen.getByRole('button', { name: 'Redo' }).props.accessibilityState).toMatchObject({ disabled: true });
  });

  it('shows the empty state and a waiting question banner', async () => {
    const onOpen = jest.fn();
    await render(
      <>
        <EmptyConversation machineName="mac" workingDirectory="/src/app" />
        <QuestionBanner question="Delete the cache?" onOpen={onOpen} />
      </>,
    );
    expect(screen.getByText(/mac/)).toBeTruthy();
    await fireEvent.press(screen.getByTestId('question-banner'));
    expect(onOpen).toHaveBeenCalledTimes(1);
  });

  it('picks an endpoint from the sheet', async () => {
    const onPick = jest.fn();
    const endpoints = [
      { id: 'ep_1', name: 'local', model: 'qwen', adapterType: 'ollama' },
      { id: 'ep_2', name: 'cloud', model: 'gpt', adapterType: 'openai' },
    ] as MuxEndpoint[];
    await render(<EndpointSheet visible endpoints={endpoints} endpoint="local" planMode={false} onPlanMode={jest.fn()} onPick={onPick} onEffort={jest.fn()} onClose={jest.fn()} />);
    await fireEvent.press(screen.getByText('cloud'));
    expect(onPick).toHaveBeenCalledWith(endpoints[1]);
  });
});
