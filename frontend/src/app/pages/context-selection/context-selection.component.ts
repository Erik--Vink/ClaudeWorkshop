import { Component, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { NL } from '../../i18n/nl';
import { SocialContext } from '../../models/social-context';
import { SessionApiService } from '../../services/session-api.service';

@Component({
  selector: 'app-context-selection',
  standalone: true,
  templateUrl: './context-selection.component.html',
  styleUrl: './context-selection.component.scss',
})
export class ContextSelectionComponent implements OnInit {
  readonly text = NL.contextSelection;

  readonly contexts = signal<SocialContext[]>([]);
  readonly selectedKey = signal<string | null>(null);
  readonly loading = signal(true);
  readonly submitting = signal(false);
  readonly validationError = signal(false);

  constructor(
    private readonly sessionApi: SessionApiService,
    private readonly router: Router,
  ) {}

  ngOnInit(): void {
    this.sessionApi.getContexts().subscribe({
      next: (contexts) => {
        this.contexts.set(contexts);
        this.loading.set(false);
      },
      error: () => {
        this.contexts.set([]);
        this.loading.set(false);
      },
    });
  }

  select(key: string): void {
    this.selectedKey.set(key);
    this.validationError.set(false);
  }

  confirm(): void {
    const key = this.selectedKey();
    if (!key || this.submitting()) {
      this.validationError.set(true);
      return;
    }

    this.submitting.set(true);
    this.sessionApi.createSession(key).subscribe({
      next: (session) => {
        this.submitting.set(false);
        this.router.navigate(['/oefensessie', session.id]);
      },
      error: () => {
        this.submitting.set(false);
        this.validationError.set(true);
      },
    });
  }
}
