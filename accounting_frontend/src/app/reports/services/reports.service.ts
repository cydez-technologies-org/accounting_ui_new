import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../shared/constants/api.constants';

// Day Book DTOs
export interface DayBookSummaryDto {
  totalGrossAmount: number;
  totalDiscount: number;
  totalTaxableAmount: number;
  totalExempted: number;
  totalTaxAmount: number;
  totalRoundOff: number;
  totalCashDiscount: number;
  totalCashAmount: number;
  totalCardAmount: number;
  totalUpiAmount: number;
  totalCreditAmount: number;
  totalBillAmount: number;
  totalSales: number;
  totalReturns: number;
  totalTransactions: number;
}

export interface DayBookTransactionDto {
  no: number;
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  mop: string;
  party: string;
  gstin: string;
  taxType: string;
  contactNo: string;
  grossAmount: number;
  discount: number;
  taxableAmount: number;
  exempted: number;
  taxAmount: number;
  roundOff: number;
  cashDiscount: number;
  cashAmount: number;
  cardAmount: number;
  upiAmount: number;
  creditAmount: number;
  billAmount: number;
}

export interface DayBookResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  summary: DayBookSummaryDto;
  transactions: DayBookTransactionDto[];
}

export interface DayBookParams {
  fromDate: string;
  toDate: string;
  customerId?: number;
  branchId?: number;
}

// Sales By Items DTOs
export interface SalesByItemsItemDto {
  itemCode: string;
  itemName: string;
  variantName?: string | null;
  quantity: number;
  costValue: number;
  saleValue: number;
  profit: number;
  profitMargin: number;
}

export interface SalesByItemsTotalDto {
  totalQuantity: number;
  totalCostValue: number;
  totalSaleValue: number;
  totalProfit: number;
}

export interface SalesByItemsResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  items: SalesByItemsItemDto[];
  total: SalesByItemsTotalDto;
}

export interface SalesByItemsParams {
  fromDate: string;
  toDate: string;
  branchId?: number;
}

// Sales Category Wise Profit DTOs
export interface SalesCategoryWiseProfitCategoryDto {
  categoryId: number;
  categoryCode: string;
  subCategory: string;
  quantity: number;
  costValue: number;
  saleValue: number;
  profit: number;
  profitMargin: number;
}

export interface SalesCategoryWiseProfitTotalDto {
  totalQuantity: number;
  totalCostValue: number;
  totalSaleValue: number;
  totalProfit: number;
  totalProfitMargin: number;
}

export interface SalesCategoryWiseProfitResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  categoryId: number | null;
  categories: SalesCategoryWiseProfitCategoryDto[];
  total: SalesCategoryWiseProfitTotalDto;
}

export interface SalesCategoryWiseProfitParams {
  fromDate: string;
  toDate: string;
  branchId?: number;
  categoryId?: number;
  customerId?: number;
}

// Invoice Wise Profit DTOs
export interface InvoiceWiseProfitInvoiceDto {
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  customer: string;
  grossAmount: number;
  discount: number;
  taxableAmount: number;
  taxAmount: number;
  roundOff: number;
  cashDiscount: number;
  billAmount: number;
  costValue: number;
  saleValue: number;
  billProfit: number;
}

export interface InvoiceWiseProfitTotalDto {
  totalGrossAmount: number;
  totalDiscount: number;
  totalTaxableAmount: number;
  totalTaxAmount: number;
  totalRoundOff: number;
  totalCashDiscount: number;
  totalBillAmount: number;
  totalCostValue: number;
  totalSaleValue: number;
  totalBillProfit: number;
}

export interface InvoiceWiseProfitResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  customerId: number | null;
  invoices: InvoiceWiseProfitInvoiceDto[];
  total: InvoiceWiseProfitTotalDto;
}

export interface InvoiceWiseProfitParams {
  fromDate: string;
  toDate: string;
  branchId?: number;
  customerId?: number;
}

// Day Wise Analysis DTOs (Analysis Reports page)
export interface GraphPointDto {
  date: string;
  dayName: string;
  value: number;
}

export interface SalesAnalysisDto {
  amount: number;
  percentageVsLastQuarter: number;
  comparisonText: string;
  graphData: GraphPointDto[];
}

export interface ProfitMarginAnalysisDto {
  amount: number;
  percentageVsLastQuarter: number;
  comparisonText: string;
  graphData: GraphPointDto[];
}

export interface MonthlyPerformanceDto {
  monthName: string;
  month: number;
  year: number;
  amount: number;
}

export interface DayWiseAnalysisResponse {
  date: string;
  totalSales: SalesAnalysisDto;
  profitMargin: ProfitMarginAnalysisDto;
  monthlyPerformance: MonthlyPerformanceDto[];
}

// Sales Profit Analysis Detail DTOs
export interface SalesProfitAnalysisDetailDto {
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  itemCode: string;
  itemName: string;
  variantName?: string | null;
  quantity: number;
  price: number;
  taxable: number;
  taxAmount: number;
  netAmount: number;
  costValue: number;
  saleValue: number;
  profit: number;
}

export interface SalesProfitAnalysisDetailTotalDto {
  totalQuantity: number;
  totalTaxable: number;
  totalTaxAmount: number;
  totalNetAmount: number;
  totalCostValue: number;
  totalSaleValue: number;
  totalProfit: number;
}

export interface SalesProfitAnalysisDetailResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  categoryId: number | null;
  itemId: number | null;
  details: SalesProfitAnalysisDetailDto[];
  total: SalesProfitAnalysisDetailTotalDto;
}

export interface SalesProfitAnalysisDetailParams {
  fromDate: string;
  toDate: string;
  branchId?: number;
  categoryId?: number;
  itemId?: number;
  invoiceNo?: string;
  customerId?: number;
}

// ==================== STOCK REPORTS ====================

// Closing Stock DTOs
export interface ClosingStockDetailDto {
  slNo: number;
  itemCode: string;
  itemName: string;
  variantName: string | null;
  unit: string;
  mrp: number;
  quantity: number;
  pRate: number;
  stockValue: number;
}

export interface ClosingStockTotalDto {
  totalQuantity: number;
  totalPRate: number;
  totalStockValue: number;
}

export interface ClosingStockResponse {
  toDate: string;
  productId: number | null;
  categoryId: number | null;
  manufacturerId: number | null;
  branchId: number | null;
  details: ClosingStockDetailDto[];
  total: ClosingStockTotalDto;
}

export interface ClosingStockParams {
  toDate?: string;
  productId?: number;
  categoryId?: number;
  manufacturerId?: number;
  branchId?: number;
  includeZeroStock?: boolean;
}

// Stock Manufacturer DTOs
export interface StockManufacturerDetailDto {
  slNo: number;
  itemCode: string;
  itemName: string;
  quantity: number;
  unit: string;
  pRate: number;
  stockValue: number;
}

export interface StockManufacturerTotalDto {
  totalQuantity: number;
  totalPRate: number;
  totalStockValue: number;
}

export interface StockManufacturerResponse {
  toDate: string;
  manufacturerId: number | null;
  manufacturerName: string | null;
  branchId: number | null;
  details: StockManufacturerDetailDto[];
  total: StockManufacturerTotalDto;
}

export interface StockManufacturerParams {
  manufacturerId?: number;
  toDate?: string;
  branchId?: number;
  includeZeroStock?: boolean;
}

// Stock History DTOs
export interface StockHistoryDetailDto {
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  party: string;
  quantityIn: number;
  quantityOut: number;
}

export interface StockHistoryTotalDto {
  totalQuantityIn: number;
  totalQuantityOut: number;
}

export interface StockHistoryResponse {
  fromDate: string;
  toDate: string;
  productId: number;
  productCode: string;
  productName: string;
  branchId: number | null;
  details: StockHistoryDetailDto[];
  total: StockHistoryTotalDto;
}

export interface StockHistoryParams {
  productId: number;
  variantId?: number;
  fromDate?: string;
  toDate?: string;
  branchId?: number;
}

// Stock Category DTOs
export interface StockCategoryDetailDto {
  slNo: number;
  itemCode: string;
  itemName: string;
  quantity: number;
  unit: string;
  pRate: number;
  stockValue: number;
}

export interface StockCategoryTotalDto {
  totalQuantity: number;
  totalPRate: number;
  totalStockValue: number;
}

export interface StockCategoryResponse {
  toDate: string;
  categoryId: number | null;
  categoryName: string | null;
  branchId: number | null;
  details: StockCategoryDetailDto[];
  total: StockCategoryTotalDto;
}

export interface StockCategoryParams {
  categoryId?: number;
  toDate?: string;
  branchId?: number;
  includeZeroStock?: boolean;
}

// ==================== TAX REPORTS ====================

// Sales Register DTOs
export interface SalesRegisterDetailDto {
  no: number;
  invoiceDate: string;
  invoiceNo: string;
  refNo: string;
  party: string;
  narration: string;
  gstin: string;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
}

export interface SalesRegisterTotalDto {
  totalTaxableAmount: number;
  totalTaxAmount: number;
  totalAmount: number;
}

export interface SalesRegisterResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  customerId: number | null;
  details: SalesRegisterDetailDto[];
  total: SalesRegisterTotalDto;
}

export interface SalesRegisterParams {
  fromDate: string;
  toDate: string;
  customerId?: number;
  branchId?: number;
}

// Purchase Register DTOs
export interface PurchaseRegisterDetailDto {
  no: number;
  invoiceDate: string;
  invoiceNo: string;
  refNo: string;
  party: string;
  narration: string;
  gstin: string;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
}

export interface PurchaseRegisterTotalDto {
  totalTaxableAmount: number;
  totalTaxAmount: number;
  totalAmount: number;
}

export interface PurchaseRegisterResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  vendorId: number | null;
  details: PurchaseRegisterDetailDto[];
  total: PurchaseRegisterTotalDto;
}

export interface PurchaseRegisterParams {
  fromDate: string;
  toDate: string;
  vendorId?: number;
  branchId?: number;
}

// Tax Split DTOs (shared by Sales & Purchase Tax Split)
export interface TaxSplitDetailDto {
  no: number;
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  party: string;
  mop: string;
  gstin: string;
  amount0: number;
  sgst0: number;
  cgst0: number;
  amount1: number;
  sgst1: number;
  cgst1: number;
  amount3: number;
  sgst3: number;
  cgst3: number;
  amount5: number;
  sgst5: number;
  cgst5: number;
  amount12: number;
  sgst12: number;
  cgst12: number;
  amount18: number;
  sgst18: number;
  cgst18: number;
  amount40: number;
  sgst40: number;
  cgst40: number;
  cashDiscount: number;
  roundOff: number;
  total: number;
}

export interface TaxSplitTotalDto {
  amount0: number;
  sgst0: number;
  cgst0: number;
  amount1: number;
  sgst1: number;
  cgst1: number;
  amount3: number;
  sgst3: number;
  cgst3: number;
  amount5: number;
  sgst5: number;
  cgst5: number;
  amount12: number;
  sgst12: number;
  cgst12: number;
  amount18: number;
  sgst18: number;
  cgst18: number;
  amount40: number;
  sgst40: number;
  cgst40: number;
  cashDiscount: number;
  roundOff: number;
  total: number;
}

export interface SalesTaxSplitResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  details: TaxSplitDetailDto[];
  total: TaxSplitTotalDto;
}

export interface PurchaseTaxSplitResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  details: TaxSplitDetailDto[];
  total: TaxSplitTotalDto;
}

export interface TaxSplitParams {
  fromDate: string;
  toDate: string;
  branchId?: number;
}

// Sales Tax Split Summary DTOs
export interface SalesTaxSplitSummaryDetailDto {
  taxRate: number;
  taxableAmount: number;
  sgstAmount: number;
  cgstAmount: number;
  igstAmount: number;
  totalTax: number;
  total: number;
}

export interface SalesTaxSplitSummaryResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  details: SalesTaxSplitSummaryDetailDto[];
  total: any;
}

// GSTR1 DTOs
export interface Gstr1DetailDto {
  no: number;
  invoiceDate: string;
  invoiceNo: string;
  party: string;
  gstin: string;
  placeOfSupply: string;
  invoiceType: string;
  taxableAmount: number;
  igstAmount: number;
  cgstAmount: number;
  sgstAmount: number;
  totalTax: number;
  totalAmount: number;
}

export interface Gstr1Response {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  details: Gstr1DetailDto[];
  total: any;
}

export interface CommonReportParams {
  fromDate: string;
  toDate: string;
  branchId?: number;
}

// ==================== DAY END REPORT DTOs ====================

export interface SalesSummaryDto {
  totalSales: number;
  totalReturn: number;
  totalCharges: number;
  totalDiscount: number;
  totalTaxAmount: number;
  totalRoundOff: number;
  netSales: number;
}

export interface CashFlowSummaryDto {
  openingCash: number;
  salesInCash: number;
  salesInCredit: number;
  salesInCard: number;
  salesInUpi: number;
  salesReturnCash: number;
  salesReturnCard: number;
  salesReturnCreditNote: number;
  salesOrderAdvanceCash: number;
  salesOrderAdvanceCard: number;
  purchaseCash: number;
  purchaseCredit: number;
  purchaseReturnCash: number;
  purchaseReturnCredit: number;
  receiptInCash: number;
  paymentInCash: number;
  netCashOnHand: number;
}

export interface DayEndReportResponse {
  reportDate: string;
  isClosed: boolean;
  closingId: number | null;
  shopOpeningTime: string;
  canCloseDayEnd: boolean;
  salesSummary: SalesSummaryDto;
  cashFlowSummary: CashFlowSummaryDto;
}

export interface CloseDayEndRequest {
  closingDate: string;
  branchId: number;
  transferLedgerId: number;
  nextDayOpeningBalance: number;
  notes: string;
}

@Injectable({
  providedIn: 'root'
})
export class ReportsService {
  private readonly resourceUrl = `${API_BASE_URL}/Reports`;

  constructor(private readonly http: HttpClient) { }

  getDayBook(params: DayBookParams): Observable<DayBookResponse> {
    return this.http.get<DayBookResponse>(`${this.resourceUrl}/DayBook`, { params: params as any });
  }

  getSalesByItems(params: SalesByItemsParams): Observable<SalesByItemsResponse> {
    return this.http.get<SalesByItemsResponse>(`${this.resourceUrl}/SalesByItems`, { params: params as any });
  }

  getSalesCategoryWiseProfit(params: SalesCategoryWiseProfitParams): Observable<SalesCategoryWiseProfitResponse> {
    return this.http.get<SalesCategoryWiseProfitResponse>(`${this.resourceUrl}/SalesCategoryWiseProfit`, { params: params as any });
  }

  getInvoiceWiseProfit(params: InvoiceWiseProfitParams): Observable<InvoiceWiseProfitResponse> {
    return this.http.get<InvoiceWiseProfitResponse>(`${this.resourceUrl}/InvoiceWiseProfit`, { params: params as any });
  }

  getSalesProfitAnalysisDetail(params: SalesProfitAnalysisDetailParams): Observable<SalesProfitAnalysisDetailResponse> {
    return this.http.get<SalesProfitAnalysisDetailResponse>(`${this.resourceUrl}/SalesProfitAnalysisDetail`, { params: params as any });
  }

  getAreaWise(params: { fromDate: string; toDate: string; branchId?: number }): Observable<any> {
    return this.http.get<any>(`${this.resourceUrl}/AreaWise`, { params: params as any });
  }

  getAreaWiseSummary(params: { fromDate: string; toDate: string; branchId?: number }): Observable<any> {
    return this.http.get<any>(`${this.resourceUrl}/AreaWiseSummary`, { params: params as any });
  }

  // ==================== STOCK REPORTS ====================

  getClosingStock(params: ClosingStockParams): Observable<ClosingStockResponse> {
    return this.http.get<ClosingStockResponse>(`${this.resourceUrl}/ClosingStock`, { params: params as any });
  }

  getStockManufacturer(params: StockManufacturerParams): Observable<StockManufacturerResponse> {
    return this.http.get<StockManufacturerResponse>(`${this.resourceUrl}/StockManufacturer`, { params: params as any });
  }

  getStockHistory(params: StockHistoryParams): Observable<StockHistoryResponse> {
    return this.http.get<StockHistoryResponse>(`${this.resourceUrl}/StockHistory`, { params: params as any });
  }

  getStockCategory(params: StockCategoryParams): Observable<StockCategoryResponse> {
    return this.http.get<StockCategoryResponse>(`${this.resourceUrl}/StockCategory`, { params: params as any });
  }

  getNegativeStock(params: { branchId?: number; categoryId?: number }): Observable<any> {
    return this.http.get<any>(`${this.resourceUrl}/NegativeStock`, { params: params as any });
  }

  // ==================== TAX REPORTS ====================

  getSalesRegister(params: SalesRegisterParams): Observable<SalesRegisterResponse> {
    return this.http.get<SalesRegisterResponse>(`${this.resourceUrl}/SalesRegister`, { params: params as any });
  }

  getPurchaseRegister(params: PurchaseRegisterParams): Observable<PurchaseRegisterResponse> {
    return this.http.get<PurchaseRegisterResponse>(`${this.resourceUrl}/PurchaseRegister`, { params: params as any });
  }

  getPurchaseTaxSplit(params: TaxSplitParams): Observable<PurchaseTaxSplitResponse> {
    return this.http.get<PurchaseTaxSplitResponse>(`${this.resourceUrl}/PurchaseTaxSplit`, { params: params as any });
  }

  getSalesTaxSplit(params: TaxSplitParams): Observable<SalesTaxSplitResponse> {
    return this.http.get<SalesTaxSplitResponse>(`${this.resourceUrl}/SalesTaxSplit`, { params: params as any });
  }

  getSalesTaxSplitSummary(params: CommonReportParams): Observable<SalesTaxSplitSummaryResponse> {
    return this.http.get<SalesTaxSplitSummaryResponse>(`${this.resourceUrl}/SalesTaxSplitSummary`, { params: params as any });
  }

  getGstr1(params: CommonReportParams): Observable<Gstr1Response> {
    return this.http.get<Gstr1Response>(`${this.resourceUrl}/GSTR1`, { params: params as any });
  }

  // Fetch day-wise analysis report for a given date (used in Analysis Reports page)
  getAnalysisReport(date: string): Observable<DayWiseAnalysisResponse> {
    return this.http.get<DayWiseAnalysisResponse>(`${this.resourceUrl}/DayWiseAnalysis`, { params: { date } });
  }

  // ==================== DAY END REPORT ====================

  getDayEndReport(date: string, branchId?: number): Observable<DayEndReportResponse> {
    const params: any = { date };
    if (branchId) {
      params.branchId = branchId;
    }
    return this.http.get<DayEndReportResponse>(`${this.resourceUrl}/DayEndReport`, { params });
  }

  closeDayEnd(payload: CloseDayEndRequest): Observable<any> {
    return this.http.post(`${this.resourceUrl}/DayEndClosing`, payload);
  }
}
