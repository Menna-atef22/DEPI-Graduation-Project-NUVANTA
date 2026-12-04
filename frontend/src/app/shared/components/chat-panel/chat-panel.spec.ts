import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { ChatPanel } from './chat-panel';

describe('ChatPanel', () => {
  let backend: HttpTestingController;

  function setup() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    backend = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(ChatPanel);
    fixture.detectChanges();
    return { fixture, panel: fixture.componentInstance };
  }

  afterEach(() => backend.verify());

  it('is closed at first and greets the user when opened', () => {
    const { panel } = setup();
    expect(panel.open()).toBe(false);
    panel.toggle();
    expect(panel.open()).toBe(true);
    expect(panel.lines()[0].from).toBe('bot');
  });

  it('sends the question, keeps the conversation id and shows the reply with its source', () => {
    const { panel } = setup();
    panel.toggle();
    panel.text = 'How do I submit a purchase request?';
    panel.send();

    const req = backend.expectOne('/api/v1/chat/messages');
    expect(req.request.body).toEqual({ message: 'How do I submit a purchase request?', conversationId: null });
    req.flush({ conversationId: 'c1', reply: 'Open Purchase Requests.', sources: ['Guide (v1.0)'], answered: true });

    const last = panel.lines().at(-1)!;
    expect(last.text).toBe('Open Purchase Requests.');
    expect(last.sources).toEqual(['Guide (v1.0)']);

    panel.text = 'and then?';
    panel.send();
    expect(backend.expectOne('/api/v1/chat/messages').request.body.conversationId).toBe('c1');
  });

  it('ignores empty messages', () => {
    const { panel } = setup();
    panel.text = '   ';
    panel.send();
    backend.expectNone('/api/v1/chat/messages');
  });

  it('shows a failure with a retry that repeats the same question', () => {
    const { panel } = setup();
    panel.toggle();
    panel.text = 'hello';
    panel.send();
    backend.expectOne('/api/v1/chat/messages').flush({}, { status: 429, statusText: 'Too Many Requests' });
    expect(panel.lines().at(-1)!.failed).toBe(true);

    panel.retry();
    const again = backend.expectOne('/api/v1/chat/messages');
    expect(again.request.body.message).toBe('hello');
    again.flush({ conversationId: 'c2', reply: 'Hi', sources: [], answered: true });
    expect(panel.lines().some((l) => l.failed)).toBe(false);
  });

  it('clear chat forgets the conversation', () => {
    const { panel } = setup();
    panel.toggle();
    panel.text = 'hello';
    panel.send();
    backend.expectOne('/api/v1/chat/messages').flush({ conversationId: 'c1', reply: 'Hi', sources: [], answered: true });

    panel.clear();
    panel.text = 'again';
    panel.send();
    expect(backend.expectOne('/api/v1/chat/messages').request.body.conversationId).toBeNull();
  });
});
