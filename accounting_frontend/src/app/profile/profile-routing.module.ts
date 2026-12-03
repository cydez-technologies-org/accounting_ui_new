import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { ProfileComponent } from './components/profile/profile.component';
import { ReferralComponent } from './components/referral/referral.component';
import { PlansComponent } from './components/plans/plans.component';

const routes: Routes = [
  { path: '', component: ProfileComponent },
  { path: 'referral', component: ReferralComponent },
  { path: 'plans', component: PlansComponent }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class ProfileRoutingModule { }
