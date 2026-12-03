export interface Distributor {
  id: number;
  companyName: string;
  address?: string;
  email?: string;
  phoneNumber?: string;
  location?: string;
  contactPersonName?: string;
  contactPersonEmail?: string;
  contactPersonPhone?: string;
  businessType?: string;
  gstin?: string;
  domain?: string;
  logoUrl?: string;
  createdDate: Date;
  updatedDate: Date;
  dealerCount: number;
  customerCount: number;
}

export interface CreateDistributor {
  companyName: string;
  address?: string;
  email?: string;
  phoneNumber?: string;
  location?: string;
  contactPersonName?: string;
  contactPersonEmail?: string;
  contactPersonPhone?: string;
  businessType?: string;
  gstin?: string;
  domain?: string;
  logo?: File;
}

export interface UpdateDistributor {
  companyName: string;
  address?: string;
  email?: string;
  phoneNumber?: string;
  location?: string;
  contactPersonName?: string;
  contactPersonEmail?: string;
  contactPersonPhone?: string;
  businessType?: string;
  gstin?: string;
  domain?: string;
  logo?: File;
}
