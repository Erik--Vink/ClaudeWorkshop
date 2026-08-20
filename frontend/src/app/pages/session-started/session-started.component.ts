import { Component, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { forkJoin } from 'rxjs';
import { NL } from '../../i18n/nl';
import { SessionApiService } from '../../services/session-api.service';
import { PersonaSummary, RevealedTrait } from '../../models/persona';
import { Message } from '../../models/message';
import { ConversationComponent } from './conversation/conversation.component';

type ViewStatus = 'generating' | 'ready' | 'error' | 'notFound';

@Component({
  selector: 'app-session-started',
  standalone: true,
  imports: [ConversationComponent],
  templateUrl: './session-started.component.html',
  styleUrl: './session-started.component.scss',
})
export class SessionStartedComponent implements OnInit {
  readonly text = NL.sessionStarted;
  readonly personaText = NL.persona;

  sessionId = '';

  readonly status = signal<ViewStatus>('generating');
  readonly contextLabel = signal<string | null>(null);
  readonly persona = signal<PersonaSummary | null>(null);
  readonly showHintChoices = signal(false);
  readonly nothingLeft = signal(false);
  readonly hintPending = signal(false);
  readonly sessionMessages = signal<Message[]>([]);
  readonly sessionStatus = signal<string>('active');

  constructor(
    private readonly route: ActivatedRoute,
    private readonly sessionApi: SessionApiService,
  ) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.status.set('notFound');
      return;
    }

    this.sessionId = id;
    this.start();
  }

  start(): void {
    this.status.set('generating');

    forkJoin({
      session: this.sessionApi.startSession(this.sessionId),
      contexts: this.sessionApi.getContexts(),
    }).subscribe({
      next: ({ session, contexts }) => {
        const match = contexts.find((c) => c.key === session.context);
        this.contextLabel.set(match?.label ?? session.context);
        this.persona.set(session.persona ?? null);
        this.sessionMessages.set(session.messages);
        this.sessionStatus.set(session.status);
        this.nothingLeft.set(false);
        this.status.set('ready');
      },
      error: (err) => {
        if (err.status === 404) {
          this.status.set('notFound');
        } else {
          this.status.set('error');
        }
      },
    });
  }

  openHintChoices(): void {
    this.showHintChoices.set(true);
  }

  cancelHintChoices(): void {
    this.showHintChoices.set(false);
  }

  requestHint(mode: 'all' | 'one'): void {
    this.hintPending.set(true);
    this.sessionApi.requestHint(this.sessionId, mode).subscribe({
      next: (hint) => {
        const current = this.persona();
        if (current) {
          this.persona.set({
            ...current,
            revealed: hint.revealed,
            remainingHiddenCount: hint.remainingHiddenCount,
          });
        }
        this.nothingLeft.set(hint.nothingLeft);
        this.showHintChoices.set(false);
        this.hintPending.set(false);
      },
      error: () => {
        this.hintPending.set(false);
      },
    });
  }

  trackByUnit(_: number, trait: RevealedTrait): string {
    return trait.unit;
  }
}
