import { Routes } from '@angular/router';
import { ContextSelectionComponent } from './pages/context-selection/context-selection.component';
import { SessionStartedComponent } from './pages/session-started/session-started.component';

export const routes: Routes = [
  { path: '', redirectTo: 'oefensessie/nieuw', pathMatch: 'full' },
  { path: 'oefensessie/nieuw', component: ContextSelectionComponent },
  { path: 'oefensessie/:id', component: SessionStartedComponent },
];
