import { Component, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { forkJoin } from 'rxjs';
import { NL } from '../../i18n/nl';
import { SessionApiService } from '../../services/session-api.service';

@Component({
  selector: 'app-session-started',
  standalone: true,
  templateUrl: './session-started.component.html',
  styleUrl: './session-started.component.scss',
})
export class SessionStartedComponent implements OnInit {
  readonly text = NL.sessionStarted;

  readonly contextLabel = signal<string | null>(null);
  readonly notFound = signal(false);

  constructor(
    private readonly route: ActivatedRoute,
    private readonly sessionApi: SessionApiService,
  ) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.notFound.set(true);
      return;
    }

    forkJoin({
      session: this.sessionApi.getSession(id),
      contexts: this.sessionApi.getContexts(),
    }).subscribe({
      next: ({ session, contexts }) => {
        const match = contexts.find((c) => c.key === session.context);
        this.contextLabel.set(match?.label ?? session.context);
      },
      error: () => this.notFound.set(true),
    });
  }
}
