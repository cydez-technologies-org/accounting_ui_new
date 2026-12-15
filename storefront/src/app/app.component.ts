import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ShopContextService } from './core/shop/shop-context.service';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss',
})
export class AppComponent {
  private readonly context = inject(ShopContextService);
  protected readonly state = this.context.state;
  protected readonly shop = this.context.shop;
  protected readonly host = this.context.host;
}
