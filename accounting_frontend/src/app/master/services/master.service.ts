import { HttpClient, HttpParams, HttpEventType } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { API_BASE_URL } from '../../shared/constants/api.constants';

// DTO for paginated items response from getItemsByBranch
export interface PaginatedResult<T> {
  data: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

export interface CategoryItemDto {
  id: number;
  itemCode: string;
  barcode: string;
  itemName: string;
  stock: number;
  salesRate: number;
  purchaseRate: number;
  tax: number;
  imageUrl: string;
  branchId: number;
}

export interface CategoryDto {
  id: number;
  categoryCode: string;
  categoryName: string;
  items?: CategoryItemDto[];
  itemCount?: number;
}

export interface CreateCategoryDto {
  categoryName: string;
}

export type UpdateCategoryDto = CreateCategoryDto;

export enum ItemClass {
  General = 0,
  Raw = 1,
  Service = 2
}

export enum VariantType {
  None = 0,
  Qty = 1,
  Feature = 2
}

export interface VariantInputDto {
  name: string;
  multiplier: number;
  price?: number;
  mrp?: number;
  saleRate?: number;
  purchaseRate?: number;
  tax?: number;
  stock?: number;
  barcode?: string;
  sortOrder?: number;
}

export interface ItemVariantDto {
  id: number;
  itemId: number;
  name: string;
  multiplier: number;
  price: number;
  calculatedPrice?: number;
  mrp: number;
  saleRate: number;
  purchaseRate: number;
  tax: number;
  stock: number;
  barcode?: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface ItemDto {
  id: number;
  itemCode: string;
  barcode?: string | null;
  itemName: string;
  categoryId: number;
  categoryName?: string | null;
  itemClass: ItemClass;
  purchaseRate: number;
  salesRate: number;
  mrp?: number;
  stock: number;
  tax: number;
  purchaseGstType?: string | null;
  saleGstType?: string | null;
  gstType?: string | null;
  salesInclusive?: boolean;
  purchaseInclusive?: boolean;
  cost?: number;
  gstInPurchaseRate?: number;
  gstInSalesRate?: number;
  hsnCode?: string | null;
  regionalName?: string | null;
  switchToRegionalLanguage?: boolean;
  manufacturerId?: number | null;
  manufacturerName?: string | null;
  unit?: string | null;
  netWeight?: number | null;
  rack?: string | null;
  imageUrl?: string | null;
  branchId?: number;
  branchName?: string | null;
  regionalLanguage?: string | null;
  isActive?: boolean;
  hasVariants?: boolean;
  variantType?: string | number | null;
  baseUnit?: string | null;
  variants?: ItemVariantDto[];
  serialNumberAvailable?: boolean;
}

export interface CreateItemDto {
  branchIds: number[];
  barcode?: string;
  itemName: string;
  categoryId: number;
  itemClass: ItemClass;
  purchaseRate: number;
  salesRate: number;
  mrp: number;
  stock: number;
  tax: number;
  hsnCode?: string;
  regionalName?: string;
  manufacturerId?: number | null;
  salesInclusive: boolean;
  purchaseInclusive: boolean;
  unit?: string;
  netWeight?: string;
  rack?: string;
  image?: File | null;
  variantType: VariantType;
  baseUnit?: string;
  hasVariants: boolean;
  variants?: VariantInputDto[];
}

export interface UpdateItemDto {
  itemCode: string;
  barcode?: string;
  itemName: string;
  categoryId: number;
  itemClass: ItemClass;
  purchaseRate: number;
  salesRate: number;
  mrp: number;
  stock: number;
  tax: number;
  hsnCode?: string;
  regionalName?: string;
  manufacturerId?: number | null;
  salesInclusive: boolean;
  purchaseInclusive: boolean;
  unit?: string;
  netWeight?: string;
  rack?: string;
  image?: File | null;
  variantType?: VariantType;
  baseUnit?: string;
  hasVariants?: boolean;
  variants?: VariantInputDto[];
}

export interface VendorDto {
  id: number;
  vendorCode: string;
  vendorName: string;
  contactPerson?: string | null;
  mobileNumber?: string | null;
  email?: string | null;
  gstNumber?: string | null;
}

export interface CreateVendorDto {
  vendorName: string;
  contactPerson?: string;
  mobileNumber?: string;
  email?: string;
}

export interface UpdateVendorDto {
  vendorName: string;
  contactPerson?: string;
  mobileNumber?: string;
  email?: string;
}

export interface CustomerDto {
  id: number;
  name: string;
  customersId?: string | null;
  mobileNumber?: string | null;
  email?: string | null;
  location?: string | null;
  outstandingBalance: number;
  availableCredit: number;
  totalPurchases: number;
  creditLimit: number;
  openingBalance: number;
  branchId?: number | null;
  branchName?: string | null;
  gstin?: string | null;
}

export interface CreateCustomerDto {
  name: string;
  mobileNumber?: string;
  email?: string;
  location?: string;
  creditLimit?: number;
  openingBalance?: number;
  gstin?: string;
  branchId: number;
}

export interface UpdateCustomerDto {
  name: string;
  customersId?: string;
  mobileNumber?: string;
  email?: string;
  location?: string;
  creditLimit?: number;
  openingBalance?: number;
  gstin?: string;
}

export interface ManufacturerDto {
  id: number;
  code: string;
  name: string;
  email?: string | null;
  phone?: string | null;
}

export interface CreateManufacturerDto {
  name: string;
  email?: string;
  phone?: string;
}

export interface UpdateManufacturerDto {
  name: string;
  email?: string;
  phone?: string;
}

export interface LedgerDto {
  id: number;
  ledgerCode?: string | null;
  title: string;
  accountGroupId: number;
  accountGroupName?: string | null;
  storeId?: number | null;
  storeName?: string | null;
  branchId?: number | null;
  branchName?: string | null;
}

export interface CreateLedgerDto {
  title: string;
  accountGroupId: number;
  branchId?: number | null;
}

export type UpdateLedgerDto = CreateLedgerDto;

export interface AccountGroupDto {
  id: number;
  groupCode: string;
  groupName: string;
  baseGroupId: number;
  baseGroupName: string;
}

export interface LedgerTransactionDto {
  no: number;
  invoiceDate: string;
  particular: string;
  invoiceType: string;
  invoiceNumber: string;
  debitAmount: number;
  creditAmount: number;
  balanceAmount: number;
}

export interface LedgerTransactionResponse {
  ledgerId: number;
  ledgerTitle: string;
  accountGroupName: string;
  openingBalance: number;
  closingBalance: number;
  transactions: LedgerTransactionDto[];
}

export interface SalesmanDto {
  id: number;
  name: string;
  salesmanId: string;
  mobileNumber?: string | null;
  email?: string | null;
  totalSales: number;
  commission: number;
}

export interface CreateSalesmanDto {
  name: string;
  mobileNumber?: string;
  email?: string;
  totalSales: number;
  commission: number;
  branchId: number;
}

export interface UpdateSalesmanDto {
  name: string;
  salesmanId?: string;
  mobileNumber?: string;
  email?: string;
  totalSales: number;
  commission: number;
}

// ── Item import DTOs ──
export interface ItemImportResult {
  message: string;
  success: boolean;
  importedRecords?: number;
  failedRecords?: number;
  errors?: Array<{ row: number; message: string }>;
}

export interface ItemImportHistoryEntry {
  id: string;
  branchIds?: string;
  fileName?: string | null;
  dataType?: string | null;
  totalRows?: number;
  imported?: number;
  skipped?: number;
  errors?: number;
  source?: string | null;
  importedAt?: string;
}

export interface UploadProgress {
  percent: number;
  message?: string;
  result?: ItemImportResult;
}

// Stock Movement History DTOs
export interface StockMovementEntryDto {
  movementType: string;
  referenceNumber: string;
  referenceId: number;
  quantityMoved: number;
  stockAfterMovement: number;
  rate: number;
  taxPercent: number;
  taxAmount: number;
  totalAmount: number;
  movementDate: string;
  partyName: string;
  remarks?: string;
}

export interface ItemStockMovementHistoryDto {
  itemId: number;
  itemCode: string;
  itemName: string;
  currentStock: number;
  movements: StockMovementEntryDto[];
}

@Injectable({
  providedIn: 'root'
})
export class MasterService {

  constructor(private readonly http: HttpClient) { }

   getItems(page: number = 1, pageSize: number = 10): Observable<any> {
   return this.http.get(`${API_BASE_URL}/Pos/items/all?page=${page}&pageSize=${pageSize}`);
 }

 getItemsByCategory(categoryId: number, page: number = 1, pageSize: number = 10): Observable<any> {
   return this.http.get(`${API_BASE_URL}/items?page=${page}&pageSize=${pageSize}&categoryId=${categoryId}`);
 }

  getItemsByBranch(
    branchId: number,
    page: number = 1,
    pageSize: number = 100,
    search?: string,
    categoryId?: number
  ): Observable<any> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString())
      .set('branchId', branchId.toString());

    if (search) {
      params = params.set('search', search);
    }
    if (categoryId !== undefined && categoryId !== null) {
      params = params.set('categoryId', categoryId.toString());
    }

    return this.http.get<any>(`${API_BASE_URL}/Items`, { params });
  }

  getItemWithVariants(id: number): Observable<ItemDto> {
    return this.http.get<ItemDto>(`${API_BASE_URL}/items/${id}`);
  }

  createItem(payload: FormData): Observable<ItemDto> {
    return this.http.post<ItemDto>(`${API_BASE_URL}/items`, payload);
  }

  updateItem(id: number, payload: FormData): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/items/${id}`, payload);
  }

  deleteItem(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/items/${id}`);
  }

  getCategories(): Observable<CategoryDto[]> {
    return this.http.get<CategoryDto[]>(`${API_BASE_URL}/Pos/categories`);
  }

  createCategory(payload: CreateCategoryDto): Observable<CategoryDto> {
    return this.http.post<CategoryDto>(`${API_BASE_URL}/category`, payload);
  }

  updateCategory(id: number, payload: UpdateCategoryDto): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/category/${id}`, payload);
  }

  deleteCategory(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/category/${id}`);
  }

  getVendors(): Observable<VendorDto[]> {
    return this.http.get<VendorDto[]>(`${API_BASE_URL}/vendor`);
  }

  createVendor(payload: CreateVendorDto): Observable<VendorDto> {
    return this.http.post<VendorDto>(`${API_BASE_URL}/vendor`, payload);
  }

  updateVendor(id: number, payload: UpdateVendorDto): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/vendor/${id}`, payload);
  }

  deleteVendor(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/vendor/${id}`);
  }

  getCustomers(): Observable<CustomerDto[]> {
    return this.http.get<CustomerDto[]>(`${API_BASE_URL}/customer`);
  }

  createCustomer(payload: CreateCustomerDto): Observable<CustomerDto> {
    return this.http.post<CustomerDto>(`${API_BASE_URL}/customer`, payload);
  }

  updateCustomer(id: number, payload: UpdateCustomerDto): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/customer/${id}`, payload);
  }

  deleteCustomer(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/customer/${id}`);
  }

  getManufacturers(): Observable<ManufacturerDto[]> {
    return this.http.get<ManufacturerDto[]>(`${API_BASE_URL}/manufacturer`);
  }

  createManufacturer(payload: CreateManufacturerDto): Observable<ManufacturerDto> {
    return this.http.post<ManufacturerDto>(`${API_BASE_URL}/manufacturer`, payload);
  }

  updateManufacturer(id: number, payload: UpdateManufacturerDto): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/manufacturer/${id}`, payload);
  }

  deleteManufacturer(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/manufacturer/${id}`);
  }

  getLedgers(): Observable<LedgerDto[]> {
    return this.http.get<LedgerDto[]>(`${API_BASE_URL}/ledger`);
  }

  filterLedgers(branchId: number, type: string): Observable<LedgerDto[]> {
    const params = new HttpParams()
      .set('branchId', branchId.toString())
      .set('type', type);
    return this.http.get<LedgerDto[]>(`${API_BASE_URL}/Ledger/filter`, { params });
  }

  createLedger(payload: CreateLedgerDto): Observable<LedgerDto> {
    return this.http.post<LedgerDto>(`${API_BASE_URL}/ledger`, payload);
  }

  updateLedger(id: number, payload: UpdateLedgerDto): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/ledger/${id}`, payload);
  }

  deleteLedger(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/ledger/${id}`);
  }

  getAccountGroups(): Observable<AccountGroupDto[]> {
    return this.http.get<AccountGroupDto[]>(`${API_BASE_URL}/AccountGroup`);
  }

  getLedgerTransactions(id: number, fromDate?: string, toDate?: string): Observable<LedgerTransactionResponse> {
    let params = new HttpParams();
    if (fromDate) params = params.set('fromDate', fromDate);
    if (toDate) params = params.set('toDate', toDate);
    return this.http.get<LedgerTransactionResponse>(`${API_BASE_URL}/Ledger/${id}/transactions`, { params });
  }

  getSalesmen(): Observable<SalesmanDto[]> {
    return this.http.get<SalesmanDto[]>(`${API_BASE_URL}/salesman`);
  }

  createSalesman(payload: CreateSalesmanDto): Observable<SalesmanDto> {
    return this.http.post<SalesmanDto>(`${API_BASE_URL}/salesman`, payload);
  }

  updateSalesman(id: number, payload: UpdateSalesmanDto): Observable<void> {
    return this.http.put<void>(`${API_BASE_URL}/salesman/${id}`, payload);
  }

  deleteSalesman(id: number): Observable<void> {
    return this.http.delete<void>(`${API_BASE_URL}/salesman/${id}`);
  }
  // Fetch all branches for dropdown
  getBranches(): Observable<any> {
    return this.http.get<any>(`${API_BASE_URL}/Branch`);
  }

  // Bulk import mapped items
  bulkImportItemsMapped(payload: FormData): Observable<ItemImportResult> {
    return this.http.post<ItemImportResult>(`${API_BASE_URL}/Items/bulk-import-mapped`, payload);
  }

  bulkImportItemsMappedWithProgress(payload: any): Observable<UploadProgress> {
    return this.http.post<ItemImportResult>(`${API_BASE_URL}/Items/bulk-import-mapped`, payload, {
      observe: 'events',
      reportProgress: true
    }).pipe(
      map((event: any) => {
        if (event.type === HttpEventType.UploadProgress) {
          const total = event.total || 1;
          const percent = Math.round((event.loaded / total) * 100);
          return { percent, message: 'Uploading...' } as UploadProgress;
        }
        if (event.type === HttpEventType.Response) {
          return { percent: 100, message: 'Completed', result: event.body as ItemImportResult } as UploadProgress;
        }
        return { percent: 0, message: 'Starting...' } as UploadProgress;
      })
    );
  }

  // Fetch past imports
  getItemImportHistory(): Observable<ItemImportHistoryEntry[]> {
    return this.http.get<ItemImportHistoryEntry[]>(`${API_BASE_URL}/Items/import-history`);
  }

  getStockMovementHistory(itemId: number, fromDate: string, toDate: string): Observable<ItemStockMovementHistoryDto> {
    const params = new HttpParams()
      .set('fromDate', fromDate)
      .set('toDate', toDate);
    return this.http.get<ItemStockMovementHistoryDto>(`${API_BASE_URL}/Items/${itemId}/stock-movement-history`, { params });
  }

}
