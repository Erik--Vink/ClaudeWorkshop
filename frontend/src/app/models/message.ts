export interface Nudge {
  triggerTypes: string[];
  explanation: string;
  suggestion: string;
}

export interface Message {
  sender: 'user' | 'persona';
  content: string;
  sentAt: string;
  nudge?: Nudge;
}
