import { SseParser } from '@mux/sdk/rest';

/** The chat stream's XHR transport (lib/sseTransport.ts) parses with the vendored @mux/sdk parser; these pin what it relies on. */
describe('SseParser (@mux/sdk)', () => {
  it('parses events split across arbitrary chunks', () => {
    const text =
      'event: run_accepted\ndata: {"eventType":"run_accepted","runId":"r1","sessionId":"s1"}\n\n' +
      'event: assistant_text\ndata: {"contractVersion":2,"eventType":"assistant_text","text":"Hel"}\n\n' +
      'event: assistant_text\ndata: {"contractVersion":2,"eventType":"assistant_text","text":"lo"}\n\n';
    for (let size = 1; size <= text.length; size++) {
      const parser = new SseParser();
      const events = [];
      for (let i = 0; i < text.length; i += size) events.push(...parser.push(text.slice(i, i + size)));
      events.push(...parser.end());
      expect(events.map((e) => e.event)).toEqual(['run_accepted', 'assistant_text', 'assistant_text']);
      expect(JSON.parse(events[1].data).text).toBe('Hel');
    }
  });

  it('handles CRLF and lone CR line endings, including a CR at a chunk boundary', () => {
    const parser = new SseParser();
    const events = [...parser.push('event: a\r'), ...parser.push('\ndata: 1\r\n\r\nevent: b\rdata: 2\r\r'), ...parser.end()];
    expect(events.map((e) => [e.event, e.data])).toEqual([
      ['a', '1'],
      ['b', '2'],
    ]);
  });

  it('joins multi-line data, ignores comments, keeps ids, and defaults the event name', () => {
    const parser = new SseParser();
    const events = parser.push(': keep-alive\nid: 7\ndata: line1\ndata: line2\n\n');
    expect(events).toEqual([{ event: 'message', data: 'line1\nline2', id: '7' }]);
  });

  it('dispatches an unterminated final event at end of stream', () => {
    const parser = new SseParser();
    expect(parser.push('event: done\ndata: {}')).toEqual([]);
    expect(parser.end()).toEqual([{ event: 'done', data: '{}' }]);
  });
});
