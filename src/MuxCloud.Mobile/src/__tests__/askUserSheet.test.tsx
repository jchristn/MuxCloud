import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { AskUserSheet, type QuestionAnswer } from '@/components/AskUserSheet';
import { initI18n } from '@/i18n/runtime';
import { questionFrom } from '@/lib/questions';
import type { MuxQuestion } from '@/types/mux';

jest.mock('react-native-keyboard-controller', () => jest.requireActual('react-native-keyboard-controller/jest'));
jest.mock('react-native-safe-area-context', () => jest.requireActual('react-native-safe-area-context/jest/mock').default);

const frame = { runId: 'r1', sessionId: 's1', questionId: 'q1', question: 'Delete the build cache?', allowOther: true, allowSkip: true };

async function renderSheet(question: MuxQuestion): Promise<QuestionAnswer[]> {
  const answers: QuestionAnswer[] = [];
  const onAnswer = jest.fn(async (_q: MuxQuestion, a: QuestionAnswer) => {
    answers.push(a);
  });
  await render(<AskUserSheet question={question} visible onClose={() => undefined} onAnswer={onAnswer} />);
  return answers;
}

describe('AskUserSheet', () => {
  it('renders a confirm question as localized Yes and No that send the wire labels', async () => {
    const i18n = initI18n('de');
    await i18n.changeLanguage('de');
    const answers = await renderSheet(questionFrom({ ...frame, kind: 'confirm' }, 0)!);
    expect(screen.getByText('Ja')).toBeTruthy();
    expect(screen.getByText('Nein')).toBeTruthy();
    expect(screen.queryByRole('radiogroup')).toBeNull();
    await fireEvent.press(screen.getByTestId('ask-no'));
    await waitFor(() => expect(answers).toHaveLength(1));
    expect(answers[0]).toEqual({ answers: ['No'], other: '', skip: false });
  });

  it('sends Yes with a typed note', async () => {
    const i18n = initI18n('en');
    await i18n.changeLanguage('en');
    const answers = await renderSheet(questionFrom({ ...frame, kind: 'confirm' }, 0)!);
    await fireEvent.changeText(screen.getByLabelText('Other answer'), ' but keep the logs ');
    await fireEvent.press(screen.getByTestId('ask-yes'));
    await waitFor(() => expect(answers).toHaveLength(1));
    expect(answers[0]).toEqual({ answers: ['Yes'], other: 'but keep the logs', skip: false });
  });

  it('keeps rendering a question without kind as a choice', async () => {
    const i18n = initI18n('en');
    await i18n.changeLanguage('en');
    await renderSheet(questionFrom({ ...frame, question: 'Which?', options: [{ label: 'Postgres' }, { label: 'SQLite' }] }, 0)!);
    expect(screen.getByText('Postgres')).toBeTruthy();
    expect(screen.getByText('Pick one.')).toBeTruthy();
    expect(screen.queryByTestId('ask-yes')).toBeNull();
  });
});
