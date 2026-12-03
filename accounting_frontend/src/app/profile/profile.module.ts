import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';

import { ProfileRoutingModule } from './profile-routing.module';
import { ProfileComponent } from './components/profile/profile.component';
import { ReferralComponent } from './components/referral/referral.component';
import { PlansComponent } from './components/plans/plans.component';
import { ProfileRootComponent } from './profile.component';

@NgModule({
  declarations: [
    ProfileRootComponent,
    ProfileComponent,
    ReferralComponent,
    PlansComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    RouterModule,
    ProfileRoutingModule
  ]
})
export class ProfileModule { }
