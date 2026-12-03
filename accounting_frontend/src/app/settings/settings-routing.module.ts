import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { BulkPriceComponent } from './components/bulk-price/bulk-price.component';
import { CompanySettingsComponent } from './components/company-settings/company-settings.component';
import { ReceiptTemplatesComponent } from './components/receipt-templates/receipt-templates.component';
import { DeviceSettingsComponent } from './components/device-settings/device-settings.component';
import { MasterSettingsComponent } from './components/master-settings/master-settings.component';
import { DefaultSettingsComponent } from './components/default-settings/default-settings.component';
import { PrinterConfigurationComponent } from './components/printer-configuration/printer-configuration.component';
import { GeneralSettingsComponent } from './components/general-settings/general-settings.component';
import { PaymentServicesComponent } from './components/payment-services/payment-services.component';
import { ImportDataComponent } from './components/import-data/import-data.component';
import { ImportDataMappingComponent } from './components/import-data/import-data-mapping/import-data-mapping.component';
import { ActivityLogComponent } from './components/activity-log/activity-log.component';

const routes: Routes = [
// { path: 'bulk-price', component: BulkPriceComponent },
{ path: 'company-settings', component: CompanySettingsComponent },
{ path: 'receipt-templates', component: ReceiptTemplatesComponent },
{ path: 'general-settings', component: GeneralSettingsComponent },
{ path: 'payment-services', component: PaymentServicesComponent },
{ path: 'import-data', component: ImportDataComponent },
{ path: 'import-data/mapping', component: ImportDataMappingComponent },
// { path: 'device-settings', component: DeviceSettingsComponent },
// { path: 'master-settings', component: MasterSettingsComponent },
// { path: 'default-settings', component: DefaultSettingsComponent },
{ path: 'printer-configuration', component: PrinterConfigurationComponent },
{ path: 'activity-log', component: ActivityLogComponent },
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class SettingsRoutingModule { }
