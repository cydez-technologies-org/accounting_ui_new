import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';

import { SettingsRoutingModule } from './settings-routing.module';
import { BulkPriceComponent } from './components/bulk-price/bulk-price.component';
import { CompanySettingsComponent } from './components/company-settings/company-settings.component';
import { MasterSettingsComponent } from './components/master-settings/master-settings.component';
import { ReceiptTemplatesComponent } from './components/receipt-templates/receipt-templates.component';
import { DeviceSettingsComponent } from './components/device-settings/device-settings.component';
import { DefaultSettingsComponent } from './components/default-settings/default-settings.component';
import { PrinterConfigurationComponent } from './components/printer-configuration/printer-configuration.component';
import { GeneralSettingsComponent } from './components/general-settings/general-settings.component';
import { PaymentServicesComponent } from './components/payment-services/payment-services.component';
import { AgGridAngular } from "ag-grid-angular";


@NgModule({
  declarations: [
    BulkPriceComponent,
    CompanySettingsComponent,
    MasterSettingsComponent,
    ReceiptTemplatesComponent,
    DeviceSettingsComponent,
    DefaultSettingsComponent,
    PrinterConfigurationComponent,
    GeneralSettingsComponent,
    PaymentServicesComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    SettingsRoutingModule,
    AgGridAngular
]
})
export class SettingsModule { }
