export interface Message {
  sender: 'user' | 'persona';
  content: string;
  sentAt: string;
}
