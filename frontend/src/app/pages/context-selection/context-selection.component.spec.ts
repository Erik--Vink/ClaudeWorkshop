import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { Router } from '@angular/router';
import { ContextSelectionComponent } from './context-selection.component';
import { SessionApiService } from '../../services/session-api.service';
import { SocialContext } from '../../models/social-context';
import { PracticeSession } from '../../models/practice-session';

describe('ContextSelectionComponent', () => {
  const mockContexts: SocialContext[] = [
    { key: 'feestje', label: 'Feestje', description: 'Casual, veel energie.' },
    { key: 'werkvergadering', label: 'Werkvergadering', description: 'Zakelijk, gemiddelde energie.' },
  ];

  let sessionApiSpy: jasmine.SpyObj<SessionApiService>;
  let routerSpy: jasmine.SpyObj<Router>;

  function createComponent() {
    const fixture = TestBed.createComponent(ContextSelectionComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    sessionApiSpy = jasmine.createSpyObj('SessionApiService', ['getContexts', 'createSession']);
    routerSpy = jasmine.createSpyObj('Router', ['navigate']);
    sessionApiSpy.getContexts.and.returnValue(of(mockContexts));

    TestBed.configureTestingModule({
      imports: [ContextSelectionComponent],
      providers: [
        { provide: SessionApiService, useValue: sessionApiSpy },
        { provide: Router, useValue: routerSpy },
      ],
    });
  });

  it('loads contexts on init', () => {
    const fixture = createComponent();
    expect(fixture.componentInstance.contexts()).toEqual(mockContexts);
  });

  it('disables the confirm button until a context is selected', () => {
    const fixture = createComponent();
    const button: HTMLButtonElement = fixture.nativeElement.querySelector('.confirm-button');
    expect(button.disabled).toBeTrue();

    fixture.componentInstance.select('feestje');
    fixture.detectChanges();

    expect(button.disabled).toBeFalse();
  });

  it('selecting a context updates the selected signal without starting a session', () => {
    const fixture = createComponent();
    fixture.componentInstance.select('werkvergadering');

    expect(fixture.componentInstance.selectedKey()).toBe('werkvergadering');
    expect(sessionApiSpy.createSession).not.toHaveBeenCalled();
  });

  it('confirm calls createSession and navigates to the started session on success', () => {
    const created: PracticeSession = {
      id: 'abc-123',
      context: 'feestje',
      status: 'draft',
      createdAt: '2026-08-20T00:00:00Z',
      messages: [],
    };
    sessionApiSpy.createSession.and.returnValue(of(created));

    const fixture = createComponent();
    fixture.componentInstance.select('feestje');
    fixture.componentInstance.confirm();

    expect(sessionApiSpy.createSession).toHaveBeenCalledWith('feestje');
    expect(routerSpy.navigate).toHaveBeenCalledWith(['/oefensessie', created.id]);
  });

  it('confirm without a selection shows the validation message and does not call the API', () => {
    const fixture = createComponent();
    fixture.componentInstance.confirm();

    expect(fixture.componentInstance.validationError()).toBeTrue();
    expect(sessionApiSpy.createSession).not.toHaveBeenCalled();
  });

  it('shows the empty-state message when no contexts are returned', () => {
    sessionApiSpy.getContexts.and.returnValue(of([]));

    const fixture = createComponent();
    const emptyState = fixture.nativeElement.querySelector('.empty-state');

    expect(fixture.componentInstance.contexts().length).toBe(0);
    expect(emptyState).toBeTruthy();
  });

  it('confirm surfaces a validation message when the API rejects the request', () => {
    sessionApiSpy.createSession.and.returnValue(throwError(() => ({ status: 400 })));

    const fixture = createComponent();
    fixture.componentInstance.select('feestje');
    fixture.componentInstance.confirm();

    expect(fixture.componentInstance.validationError()).toBeTrue();
    expect(routerSpy.navigate).not.toHaveBeenCalled();
  });
});
