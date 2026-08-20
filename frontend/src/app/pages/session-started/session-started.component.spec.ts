import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';
import { SessionStartedComponent } from './session-started.component';
import { SessionApiService } from '../../services/session-api.service';
import { PracticeSession } from '../../models/practice-session';
import { SocialContext } from '../../models/social-context';
import { HintResponse } from '../../models/persona';

describe('SessionStartedComponent', () => {
  const mockContexts: SocialContext[] = [
    { key: 'feestje', label: 'Feestje', description: 'Casual, veel energie.' },
  ];

  const mockSession: PracticeSession = {
    id: 'abc-123',
    context: 'feestje',
    status: 'active',
    createdAt: '2026-08-20T00:00:00Z',
    persona: {
      totalTraitUnits: 6,
      remainingHiddenCount: 6,
      revealed: [],
    },
    messages: [],
  };

  let sessionApiSpy: jasmine.SpyObj<SessionApiService>;

  function createComponent() {
    const fixture = TestBed.createComponent(SessionStartedComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    sessionApiSpy = jasmine.createSpyObj('SessionApiService', [
      'startSession',
      'getContexts',
      'requestHint',
      'sendMessage',
      'endSession',
    ]);
    sessionApiSpy.getContexts.and.returnValue(of(mockContexts));
    sessionApiSpy.startSession.and.returnValue(of(mockSession));

    TestBed.configureTestingModule({
      imports: [SessionStartedComponent],
      providers: [
        { provide: SessionApiService, useValue: sessionApiSpy },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'abc-123' }) } },
        },
      ],
    });
  });

  it('transitions from generating to ready after the persona is generated', () => {
    const fixture = createComponent();

    expect(fixture.componentInstance.status()).toBe('ready');
    expect(fixture.componentInstance.contextLabel()).toBe('Feestje');
    expect(fixture.componentInstance.persona()?.revealed.length).toBe(0);
  });

  it('shows an error state and retries via startSession when generation fails', () => {
    sessionApiSpy.startSession.and.returnValue(throwError(() => ({ status: 502 })));
    const fixture = createComponent();

    expect(fixture.componentInstance.status()).toBe('error');

    sessionApiSpy.startSession.and.returnValue(of(mockSession));
    fixture.componentInstance.start();

    expect(fixture.componentInstance.status()).toBe('ready');
    expect(sessionApiSpy.startSession).toHaveBeenCalledTimes(2);
  });

  it('reveal-all updates the persona with every revealed trait', () => {
    const hintResponse: HintResponse = {
      revealed: [
        { unit: 'name', label: 'Naam', value: 'Sanne' },
        { unit: 'age_range', label: 'Leeftijd', value: 'twintiger' },
      ],
      newlyRevealed: [
        { unit: 'name', label: 'Naam', value: 'Sanne' },
        { unit: 'age_range', label: 'Leeftijd', value: 'twintiger' },
      ],
      remainingHiddenCount: 0,
      nothingLeft: false,
    };
    sessionApiSpy.requestHint.and.returnValue(of(hintResponse));

    const fixture = createComponent();
    fixture.componentInstance.requestHint('all');

    expect(sessionApiSpy.requestHint).toHaveBeenCalledWith('abc-123', 'all');
    expect(fixture.componentInstance.persona()?.revealed.length).toBe(2);
    expect(fixture.componentInstance.persona()?.remainingHiddenCount).toBe(0);
  });

  it('reveal-one appends exactly one newly revealed trait', () => {
    const hintResponse: HintResponse = {
      revealed: [{ unit: 'name', label: 'Naam', value: 'Sanne' }],
      newlyRevealed: [{ unit: 'name', label: 'Naam', value: 'Sanne' }],
      remainingHiddenCount: 5,
      nothingLeft: false,
    };
    sessionApiSpy.requestHint.and.returnValue(of(hintResponse));

    const fixture = createComponent();
    fixture.componentInstance.requestHint('one');

    expect(fixture.componentInstance.persona()?.revealed.length).toBe(1);
    expect(fixture.componentInstance.persona()?.remainingHiddenCount).toBe(5);
  });

  it('shows the nothing-left state when a hint is requested after everything is revealed', () => {
    const hintResponse: HintResponse = {
      revealed: [],
      newlyRevealed: [],
      remainingHiddenCount: 0,
      nothingLeft: true,
    };
    sessionApiSpy.requestHint.and.returnValue(of(hintResponse));

    const fixture = createComponent();
    fixture.componentInstance.requestHint('all');

    expect(fixture.componentInstance.nothingLeft()).toBeTrue();
  });
});
