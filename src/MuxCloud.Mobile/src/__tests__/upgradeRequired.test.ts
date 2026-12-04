import { UpgradeStore, watchForUpgrade } from '@/auth/upgradeRequired';
import { storeUrl } from '@/lib/appStore';

const answer = (status: number, body: unknown) => new Response(body === undefined ? '' : JSON.stringify(body), { status });

describe('update required (426)', () => {
  it('enters the state once and keeps the first message', () => {
    const store = new UpgradeStore();
    const listener = jest.fn();
    store.subscribe(listener);
    expect(store.getState()).toEqual({ required: false, message: null });
    store.report('  Update now.  ');
    store.report('Second.');
    expect(store.getState()).toEqual({ required: true, message: 'Update now.' });
    expect(listener).toHaveBeenCalledTimes(1);
  });

  it('flags only 426 answers, reads the 2.x error shape too, and passes every answer through unchanged', async () => {
    const reported: (string | null)[] = [];
    const replies = [answer(200, { ok: true }), answer(426, { error: 'ClientUpgradeRequired', message: 'Old app.' }), answer(426, undefined)];
    const fetchImpl = watchForUpgrade((m) => reported.push(m), (async () => replies.shift()!) as typeof fetch);
    expect((await fetchImpl('https://x/a')).status).toBe(200);
    const old = await fetchImpl('https://x/b');
    expect(old.status).toBe(426);
    expect(await old.json()).toEqual({ error: 'ClientUpgradeRequired', message: 'Old app.' });
    await fetchImpl('https://x/c');
    expect(reported).toEqual(['Old app.', null]);
  });

  it('links to the App Store on iOS and Google Play on Android', () => {
    expect(storeUrl('ios', 'ai.usemux.app')).toBe('https://apps.apple.com/app/id6837555331');
    expect(storeUrl('android', 'ai.usemux.app')).toBe('https://play.google.com/store/apps/details?id=ai.usemux.app');
    expect(storeUrl('android', undefined)).toBe('https://play.google.com/store/apps/details?id=ai.usemux.app');
  });
});
