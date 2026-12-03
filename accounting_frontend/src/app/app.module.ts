import { NgModule } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { provideHighcharts } from 'highcharts-angular';
import { MAT_DIALOG_DEFAULT_OPTIONS } from '@angular/material/dialog';
import { Overlay } from '@angular/cdk/overlay';

import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';
import { AgGridModule } from 'ag-grid-angular';
import { ReasonCellEditorComponent } from './sales/components/sales-return/reason-cell-editor.component';
import { authInterceptor } from './auth/interceptors/auth.interceptor';
import { tokenRefreshInterceptor } from './auth/interceptors/token-refresh.interceptor';
import { networkErrorInterceptor } from './shared/interceptors/network-error.interceptor';
import { ToastComponent } from './shared/components/toast/toast.component';
import { ThemeToggleComponent } from './shared/components/theme-toggle/theme-toggle.component';
@NgModule({
  declarations: [
    AppComponent
  ],
  imports: [
    BrowserModule,
    AppRoutingModule,
    FormsModule,
    AgGridModule,
    ReasonCellEditorComponent,
    ToastComponent,
    ThemeToggleComponent
  ],
  providers: [
    provideHttpClient(withInterceptors([authInterceptor, tokenRefreshInterceptor, networkErrorInterceptor])),
    provideHighcharts(),
    {
      provide: MAT_DIALOG_DEFAULT_OPTIONS,
      useFactory: (overlay: Overlay) => ({ scrollStrategy: overlay.scrollStrategies.noop() }),
      deps: [Overlay]
    }
  ],
  bootstrap: [AppComponent]
})
export class AppModule { }
