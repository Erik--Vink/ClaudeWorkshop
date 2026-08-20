import { PersonaSummary } from './persona';
import { Message } from './message';

export interface PracticeSession {
  id: string;
  context: string;
  status: string;
  createdAt: string;
  persona?: PersonaSummary;
  endedBy?: string;
  endedAt?: string;
  messages: Message[];
}

export interface CreateSessionRequest {
  contextKey: string | null;
}
