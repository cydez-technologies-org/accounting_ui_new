export interface RegisterRequest {
  fullName: string;
  phone?: string | null;
  email: string;
  password: string;
  confirmPassword: string;
  role?: string;
  branchId?: number;
  referralCode?: string;
}

export interface LoginRequest {
  phoneNumber: string;
  password: string;
  rememberMe: boolean;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ResetPasswordRequest {
  email: string;
  token: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ApiMessageResponse {
  message?: string;
  errors?: string[];
}

export interface LoginResponse {
  message: string;
  accessToken: string;
  refreshToken: string;
  userId: string;
  storeId?: number;
  branchId?: number;
  role: string;
  expiresAt: string;
  inviteCode?: string;
  companyName?: string;
  logoUrl?: string;
}
