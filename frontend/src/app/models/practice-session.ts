export interface PracticeSession {
  id: string;
  context: string;
  status: string;
  createdAt: string;
}

export interface CreateSessionRequest {
  contextKey: string | null;
}
