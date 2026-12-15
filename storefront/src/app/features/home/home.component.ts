import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ShopContextService } from '../../core/shop/shop-context.service';
import { BranchHomeComponent } from '../branch-home/branch-home.component';
import { BranchPickerComponent } from '../branch-picker/branch-picker.component';

/** `/`: a branch site shows that branch; the store site shows the branch picker. */
@Component({
  selector: 'app-home',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BranchHomeComponent, BranchPickerComponent],
  template: `
    @if (branch()) {
      <app-branch-home />
    } @else {
      <app-branch-picker />
    }
  `,
})
export class HomeComponent {
  protected readonly branch = inject(ShopContextService).branch;
}
