import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SocialContext } from '../models/social-context';
import { CreateSessionRequest, PracticeSession } from '../models/practice-session';
import { HintResponse } from '../models/persona';

@Injectable({ providedIn: 'root' })
export class SessionApiService {
  constructor(private readonly http: HttpClient) {}

  getContexts(): Observable<SocialContext[]> {
    return this.http.get<SocialContext[]>('/api/contexts');
  }

  createSession(contextKey: string): Observable<PracticeSession> {
    const request: CreateSessionRequest = { contextKey };
    return this.http.post<PracticeSession>('/api/sessions', request);
  }

  getSession(id: string): Observable<PracticeSession> {
    return this.http.get<PracticeSession>(`/api/sessions/${id}`);
  }

  startSession(id: string): Observable<PracticeSession> {
    return this.http.post<PracticeSession>(`/api/sessions/${id}/start`, null);
  }

  requestHint(id: string, mode: 'all' | 'one'): Observable<HintResponse> {
    return this.http.post<HintResponse>(`/api/sessions/${id}/hints`, { mode });
  }

  sendMessage(id: string, content: string): Observable<PracticeSession> {
    return this.http.post<PracticeSession>(`/api/sessions/${id}/messages`, { content });
  }

  endSession(id: string): Observable<PracticeSession> {
    return this.http.post<PracticeSession>(`/api/sessions/${id}/end`, null);
  }
}
