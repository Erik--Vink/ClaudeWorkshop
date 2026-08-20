import { Component, input, OnInit, signal } from '@angular/core';
import { NL } from '../../../i18n/nl';
import { SessionApiService } from '../../../services/session-api.service';
import { Message } from '../../../models/message';

@Component({
  selector: 'app-conversation',
  standalone: true,
  templateUrl: './conversation.component.html',
  styleUrl: './conversation.component.scss',
})
export class ConversationComponent implements OnInit {
  readonly text = NL.conversation;

  readonly sessionId = input.required<string>();
  readonly initialMessages = input<Message[]>([]);
  readonly initialStatus = input<string>('active');

  readonly messages = signal<Message[]>([]);
  readonly status = signal<string>('active');
  readonly draft = signal('');
  readonly sendPending = signal(false);
  readonly failedContent = signal<string | null>(null);

  constructor(private readonly sessionApi: SessionApiService) {}

  ngOnInit(): void {
    this.messages.set(this.initialMessages());
    this.status.set(this.initialStatus());
  }

  get isCompleted(): boolean {
    return this.status() === 'completed';
  }

  updateDraft(value: string): void {
    this.draft.set(value);
  }

  send(): void {
    const content = this.draft().trim();
    if (!content || this.sendPending()) {
      return;
    }

    this.dispatchSend(content);
  }

  retryFailed(): void {
    const content = this.failedContent();
    if (!content) {
      return;
    }

    this.dispatchSend(content);
  }

  end(): void {
    this.sessionApi.endSession(this.sessionId()).subscribe({
      next: (session) => {
        this.messages.set(session.messages);
        this.status.set(session.status);
      },
    });
  }

  private dispatchSend(content: string): void {
    this.sendPending.set(true);
    this.sessionApi.sendMessage(this.sessionId(), content).subscribe({
      next: (session) => {
        this.messages.set(session.messages);
        this.status.set(session.status);
        this.draft.set('');
        this.failedContent.set(null);
        this.sendPending.set(false);
      },
      error: () => {
        this.failedContent.set(content);
        this.sendPending.set(false);
      },
    });
  }

  trackByIndex(index: number): number {
    return index;
  }
}
