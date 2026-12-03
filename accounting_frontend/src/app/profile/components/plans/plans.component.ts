import { Component, OnInit, OnDestroy, inject, ViewChild, ElementRef } from '@angular/core';
import { Subject, takeUntil } from 'rxjs';
import { ProfileService, PlanDto } from '../../services/profile.service';
import { SERVER_BASE_URL, RAZORPAY_KEY } from '../../../shared/constants/api.constants';
import { RazorpayService, CreateSubscriptionOrderRequest } from '../../services/razorpay.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import {
  ActiveSubscription,
  BranchSubscription,
  SubscriptionCheckResponse,
  SubscriptionService
} from '../../services/subscription.service';
declare var Razorpay: any;

@Component({
  selector: 'app-plans',
  standalone: false,
  templateUrl: './plans.component.html',
  styleUrl: './plans.component.scss'
})
export class PlansComponent implements OnInit, OnDestroy {
  private readonly profileService = inject(ProfileService);
  private readonly razorpayService = inject(RazorpayService);
  private readonly subscriptionService = inject(SubscriptionService);
  private readonly toast = inject(ToastService);
  private readonly destroy$ = new Subject<void>();

  @ViewChild('carousel') carouselRef!: ElementRef<HTMLElement>;
  @ViewChild('planSummary') planSummaryRef!: ElementRef<HTMLElement>;

  readonly serverUrl = SERVER_BASE_URL;

  plans: PlanDto[] = [];
  selectedPlan: PlanDto | null = null;
  loading = true;
  errorMessage = '';
  supportPhone: string | null = null;
  supportEmail: string | null = null;
  previewImage: string | null = null;
  branchId: number | null = null;
  branches: any[] = [];
  selectedBranchId: number | null = null;
  currentSubscription: ActiveSubscription | null = null;
  deviceId = '';

  ngOnInit(): void {

    this.profileService.getProfile().subscribe(profile => {

      this.branches = profile.branches || [];

      if (profile.branchId) {
        this.selectedBranchId = profile.branchId;
      } else if (this.branches.length > 0) {
        this.selectedBranchId = this.branches[0].id;
      }
      this.loadSubscription();

    });

    this.loadPlans();

  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadPlans(): void {
    this.loading = true;
    this.profileService.getPlans().pipe(takeUntil(this.destroy$)).subscribe({
      next: (res) => {
        this.plans = res.plans.filter(p => p.isActive);
        this.supportPhone = res.supportPhone;
        this.supportEmail = res.supportEmail;
        if (this.plans.length > 0) {
          this.selectedPlan = this.plans[0];
        }
        this.loading = false;
      },
      error: (err) => {
        this.errorMessage = getApiErrorMessage(err, 'Failed to load plans');
        this.toast.error(this.errorMessage);
        this.loading = false;
      }
    });
  }

  selectPlan(plan: PlanDto, index?: number): void {
    this.selectedPlan = plan;
    if (index != null) {
      this.scrollToCard(index);
    }
    setTimeout(() => this.scrollToSummary(), 100);
  }

  private scrollToSummary(): void {
    if (!this.planSummaryRef) return;
    this.planSummaryRef.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  public loadSubscription(branchId?: number): void {

  if (branchId) {
    this.selectedBranchId = branchId;
  }

  if (!this.selectedBranchId) return;

  this.subscriptionService
    .getBranchSubscription(this.selectedBranchId)
    .subscribe({

      next: (res: SubscriptionCheckResponse) => {

        const branchSub = res.branchSubscriptions?.[0];

        if (branchSub && branchSub.hasActiveSubscription) {
          this.currentSubscription = branchSub.activeSubscription;
        } else {
          this.currentSubscription = null;
        }

      },

      error: () => {
        console.log('No active subscription');
        this.currentSubscription = null;
      }

    });

}

  private scrollToCard(index: number): void {
    if (!this.carouselRef) return;
    const container = this.carouselRef.nativeElement;
    const card = container.querySelector(`[data-plan-index="${index}"]`) as HTMLElement;
    if (card) {
      card.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'center' });
    }
  }

  get finalPrice(): number {
    if (!this.selectedPlan) return 0;
    const discount = this.selectedPlan.saleRate * (this.selectedPlan.discountRate / 100);
    return Math.round(this.selectedPlan.saleRate - discount);
  }

  get savingsAmount(): number {
    if (!this.selectedPlan) return 0;
    return Math.round(this.selectedPlan.saleRate - this.finalPrice);
  }

  subscribe(): void {

    if (!this.selectedPlan || !this.selectedBranchId) {
      alert("Please select a branch");
      return;
    }

    if (this.selectedPlan.planType === 'Offline' && !this.deviceId.trim()) {
      alert('Please enter the Device ID for this offline plan.');
      return;
    }

    const requestBody: CreateSubscriptionOrderRequest = {
      amount: this.finalPrice,
      receipt: 'plan_' + Date.now(),
      planId: this.selectedPlan.id,
      branchId: this.selectedBranchId
    };

    if (this.selectedPlan.planType === 'Offline') {
      requestBody.deviceId = this.deviceId.trim();
    }

    this.razorpayService.createSubscriptionOrder(requestBody).subscribe({

      next: (order) => {

        const options: any = {

          key: RAZORPAY_KEY,

          amount: order.amount,

          currency: 'INR',

          name: 'Interface 360',

          description: this.selectedPlan?.planName,

          order_id: order.id,

          handler: (response: any) => {

            const verifyBody = {
              orderId: response.razorpay_order_id,
              paymentId: response.razorpay_payment_id,
              signature: response.razorpay_signature
            };

            this.razorpayService.verifySubscriptionPayment(verifyBody).subscribe({

              next: () => {

                this.razorpayService
                  .getPaymentSuccess(response.razorpay_order_id)
                  .subscribe(() => {

                    alert('Payment successful! Subscription activated.');

                  });

              },
              error: (err) => {
                this.toast.error(getApiErrorMessage(err, 'Payment verification failed'));
              }

            });

          },

          modal: {
            ondismiss: () => {
              alert('Payment cancelled');
            }
          },

          theme: {
            color: '#2568ff'
          }

        };

        const razorpay = new Razorpay(options);
        razorpay.open();

      },

      error: (err) => {
        this.toast.error(getApiErrorMessage(err, 'Failed to initiate payment'));
      }

    });

  }

  openImage(url: string): void {
    this.previewImage = url;
  }

  closeImage(): void {
    this.previewImage = null;
  }
}
