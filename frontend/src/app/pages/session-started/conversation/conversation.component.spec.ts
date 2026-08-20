import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ConversationComponent } from './conversation.component';
import { SessionApiService } from '../../../services/session-api.service';
import { PracticeSession } from '../../../models/practice-session';

@Component({
  standalone: true,
  imports: [ConversationComponent],
  template: `<app-conversation
    [sessionId]="sessionId"
    [initialMessages]="initialMessages"
    [initialStatus]="initialStatus"
  />`,
})
class HostComponent {
  sessionId = 'abc-123';
  initialMessages: PracticeSession['messages'] = [];
  initialStatus = 'active';
}

describe('ConversationComponent', () => {
  let sessionApiSpy: jasmine.SpyObj<SessionApiService>;

  function createHost() {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const debugEl = fixture.debugElement.children[0];
    const component: ConversationComponent = debugEl.componentInstance;
    return { fixture, component };
  }

  beforeEach(() => {
    sessionApiSpy = jasmine.createSpyObj('SessionApiService', ['sendMessage', 'endSession']);

    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: SessionApiService, useValue: sessionApiSpy }],
    });
  });

  it('renders the initial messages and status', () => {
    const { component } = createHost();

    expect(component.messages().length).toBe(0);
    expect(component.status()).toBe('active');
  });

  it('send posts the draft and appends both messages from the response', () => {
    const mockSession: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'active',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [
        { sender: 'user', content: 'Hoi!', sentAt: '2026-08-20T00:00:01Z' },
        { sender: 'persona', content: 'Hallo!', sentAt: '2026-08-20T00:00:02Z' },
      ],
    };
    sessionApiSpy.sendMessage.and.returnValue(of(mockSession));

    const { component } = createHost();
    component.updateDraft('Hoi!');
    component.send();

    expect(sessionApiSpy.sendMessage).toHaveBeenCalledWith('abc-123', 'Hoi!');
    expect(component.messages().length).toBe(2);
    expect(component.draft()).toBe('');
  });

  it('send with an empty draft does not call the API (EC-3)', () => {
    const { component } = createHost();
    component.updateDraft('   ');
    component.send();

    expect(sessionApiSpy.sendMessage).not.toHaveBeenCalled();
  });

  it('a failed send shows a retry state that re-posts the same content (EC-2)', () => {
    sessionApiSpy.sendMessage.and.returnValue(throwError(() => ({ status: 502 })));

    const { component } = createHost();
    component.updateDraft('Hoi!');
    component.send();

    expect(component.failedContent()).toBe('Hoi!');

    const mockSession: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'active',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [{ sender: 'user', content: 'Hoi!', sentAt: '2026-08-20T00:00:01Z' }],
    };
    sessionApiSpy.sendMessage.and.returnValue(of(mockSession));
    component.retryFailed();

    expect(sessionApiSpy.sendMessage).toHaveBeenCalledWith('abc-123', 'Hoi!');
    expect(component.failedContent()).toBeNull();
  });

  it('a completed status hides the composer and shows the ended notice', () => {
    const { fixture, component } = createHost();
    component.status.set('completed');
    fixture.detectChanges();

    const compiled: HTMLElement = fixture.nativeElement;
    expect(compiled.querySelector('.composer')).toBeNull();
    expect(compiled.querySelector('.ended-notice')).toBeTruthy();
  });

  it('renders a nudge distinct from the persona reply when a message has one (SC-003)', () => {
    const mockSession: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'active',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [
        {
          sender: 'user',
          content: 'Hoe gaat het?',
          sentAt: '2026-08-20T00:00:01Z',
          nudge: {
            triggerTypes: ['vlakke_vraag'],
            explanation: 'De vraag was vlak.',
            suggestion: 'Stel een open vraag.',
          },
        },
        { sender: 'persona', content: 'Prima!', sentAt: '2026-08-20T00:00:02Z' },
      ],
    };
    sessionApiSpy.sendMessage.and.returnValue(of(mockSession));

    const { fixture, component } = createHost();
    component.updateDraft('Hoe gaat het?');
    component.send();
    fixture.detectChanges();

    const compiled: HTMLElement = fixture.nativeElement;
    const nudgeEl = compiled.querySelector('.nudge');
    expect(nudgeEl?.textContent).toContain('De vraag was vlak.');
    expect(nudgeEl?.textContent).toContain('Stel een open vraag.');

    const personaMessage = compiled.querySelector('.message--persona');
    expect(personaMessage?.textContent?.trim()).toBe('Prima!');
  });

  it('does not render a nudge element when a message has none', () => {
    const { fixture } = createHost();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.nudge')).toBeNull();
  });

  it('end calls endSession and updates status/messages from the response', () => {
    const mockSession: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'completed',
      createdAt: '2026-08-20T00:00:00Z',
      endedBy: 'user',
      messages: [],
    };
    sessionApiSpy.endSession.and.returnValue(of(mockSession));

    const { component } = createHost();
    component.end();

    expect(sessionApiSpy.endSession).toHaveBeenCalledWith('abc-123');
    expect(component.status()).toBe('completed');
  });
});
