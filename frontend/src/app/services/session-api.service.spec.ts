import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { SessionApiService } from './session-api.service';
import { SocialContext } from '../models/social-context';
import { PracticeSession } from '../models/practice-session';
import { HintResponse } from '../models/persona';

describe('SessionApiService', () => {
  let service: SessionApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(SessionApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('getContexts sends a GET to /api/contexts and returns the response', () => {
    const mockContexts: SocialContext[] = [
      { key: 'feestje', label: 'Feestje', description: 'Casual, veel energie.' },
    ];

    service.getContexts().subscribe((contexts) => {
      expect(contexts).toEqual(mockContexts);
    });

    const req = httpMock.expectOne('/api/contexts');
    expect(req.request.method).toBe('GET');
    req.flush(mockContexts);
  });

  it('createSession sends a POST to /api/sessions with the chosen contextKey', () => {
    const mockSession: PracticeSession = {
      id: '11111111-1111-1111-1111-111111111111',
      context: 'feestje',
      status: 'draft',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [],
    };

    service.createSession('feestje').subscribe((session) => {
      expect(session).toEqual(mockSession);
    });

    const req = httpMock.expectOne('/api/sessions');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ contextKey: 'feestje' });
    req.flush(mockSession);
  });

  it('createSession surfaces a 400 error to the caller', () => {
    service.createSession('feestje').subscribe({
      next: () => fail('expected an error'),
      error: (err) => expect(err.status).toBe(400),
    });

    const req = httpMock.expectOne('/api/sessions');
    req.flush({ error: 'CONTEXT_REQUIRED' }, { status: 400, statusText: 'Bad Request' });
  });

  it('getSession sends a GET to /api/sessions/:id', () => {
    const mockSession: PracticeSession = {
      id: '11111111-1111-1111-1111-111111111111',
      context: 'feestje',
      status: 'draft',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [],
    };

    service.getSession(mockSession.id).subscribe((session) => {
      expect(session).toEqual(mockSession);
    });

    const req = httpMock.expectOne(`/api/sessions/${mockSession.id}`);
    expect(req.request.method).toBe('GET');
    req.flush(mockSession);
  });

  it('startSession sends a POST to /api/sessions/:id/start', () => {
    const mockSession: PracticeSession = {
      id: '11111111-1111-1111-1111-111111111111',
      context: 'feestje',
      status: 'active',
      createdAt: '2026-08-20T00:00:00Z',
      persona: { totalTraitUnits: 6, remainingHiddenCount: 6, revealed: [] },
      messages: [],
    };

    service.startSession(mockSession.id).subscribe((session) => {
      expect(session).toEqual(mockSession);
    });

    const req = httpMock.expectOne(`/api/sessions/${mockSession.id}/start`);
    expect(req.request.method).toBe('POST');
    req.flush(mockSession);
  });

  it('requestHint sends a POST to /api/sessions/:id/hints with the chosen mode', () => {
    const mockHint: HintResponse = {
      revealed: [{ unit: 'name', label: 'Naam', value: 'Sanne' }],
      newlyRevealed: [{ unit: 'name', label: 'Naam', value: 'Sanne' }],
      remainingHiddenCount: 5,
      nothingLeft: false,
    };

    service.requestHint('abc-123', 'one').subscribe((hint) => {
      expect(hint).toEqual(mockHint);
    });

    const req = httpMock.expectOne('/api/sessions/abc-123/hints');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ mode: 'one' });
    req.flush(mockHint);
  });

  it('sendMessage sends a POST to /api/sessions/:id/messages with the content', () => {
    const mockSession: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'active',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [{ sender: 'user', content: 'Hoi!', sentAt: '2026-08-20T00:00:01Z' }],
    };

    service.sendMessage('abc-123', 'Hoi!').subscribe((session) => {
      expect(session).toEqual(mockSession);
    });

    const req = httpMock.expectOne('/api/sessions/abc-123/messages');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ content: 'Hoi!' });
    req.flush(mockSession);
  });

  it('endSession sends a POST to /api/sessions/:id/end', () => {
    const mockSession: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'completed',
      createdAt: '2026-08-20T00:00:00Z',
      endedBy: 'user',
      endedAt: '2026-08-20T00:00:02Z',
      messages: [],
    };

    service.endSession('abc-123').subscribe((session) => {
      expect(session).toEqual(mockSession);
    });

    const req = httpMock.expectOne('/api/sessions/abc-123/end');
    expect(req.request.method).toBe('POST');
    req.flush(mockSession);
  });
});
