import { Routes } from '@angular/router';
import { adminGuard, authGuard } from './core/auth/auth.guard';
import { AccountComponent } from './features/account/account.component';
import { AdminComponent } from './features/admin/admin.component';
import { LoginComponent } from './features/login/login.component';
import { PlanCreateComponent } from './features/plans/plan-create.component';
import { PlanEditComponent } from './features/plans/plan-edit.component';
import { PlansListComponent } from './features/plans/plans-list.component';
import { ConceptStudyComponent } from './features/study/concept-study.component';
import { TodayComponent } from './features/today/today.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: 'today', component: TodayComponent, canActivate: [authGuard] },
  { path: 'plans', component: PlansListComponent, canActivate: [authGuard] },
  { path: 'plans/new', component: PlanCreateComponent, canActivate: [authGuard] },
  { path: 'plans/:planId/edit', component: PlanEditComponent, canActivate: [authGuard] },
  { path: 'concepts/:conceptId/study', component: ConceptStudyComponent, canActivate: [authGuard] },
  { path: 'account', component: AccountComponent, canActivate: [authGuard] },
  { path: 'admin', component: AdminComponent, canActivate: [adminGuard] },
  { path: '', redirectTo: 'today', pathMatch: 'full' },
  { path: '**', redirectTo: 'today' },
];
