import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./features/study-plans/study-plans-dashboard/study-plans-dashboard.component').then(
        (m) => m.StudyPlansDashboardComponent
      ),
  },
  {
    path: 'plans/new',
    loadComponent: () =>
      import('./features/study-plans/create-study-plan/create-study-plan.component').then(
        (m) => m.CreateStudyPlanComponent
      ),
  },
  {
    path: 'plans/:planId/review',
    loadComponent: () =>
      import('./features/reviews/review-session/review-session.component').then(
        (m) => m.ReviewSessionComponent
      ),
  },
  {
    path: '**',
    redirectTo: '',
  },
];
