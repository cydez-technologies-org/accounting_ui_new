# SuperAdmin Implementation Guide

## Overview
A **SuperAdmin** role has been implemented for **Cydez Technologies** to provide oversight and supervision of the entire Billing Management System across all tenants/stores.

## SuperAdmin Credentials

### Hardcoded Login Details:
- **Email:** `admin@cydeztechnologies.com`
- **Password:** `CydezSuper@2026`
- **Company:** Cydez Technologies
- **Role:** SuperAdmin

## Key Features

### 1. Unrestricted Access
- SuperAdmin bypasses all tenant (store/branch) restrictions
- Can view and manage data across all stores and branches
- Has access to all administrative functions

### 2. Protected Account
- The SuperAdmin account cannot have its role changed through the standard change-role endpoint
- Protected from accidental deletion or modification

### 3. Role Hierarchy
```
SuperAdmin (Cydez Technologies) - Full system oversight
    ↓
Administrator - Full store access
    ↓
Manager - Branch-level management
    ↓
Staff - Limited branch access
```

## API Endpoints

### Initialize SuperAdmin
**POST** `/api/account/init-superadmin`

Initializes the SuperAdmin account for Cydez Technologies. This endpoint is open (no authentication required) and can be called once during system setup.

**Response:**
```json
{
  "message": "SuperAdmin for Cydez Technologies created successfully",
  "email": "admin@cydeztechnologies.com",
  "password": "CydezSuper@2026",
  "company": "Cydez Technologies",
  "role": "SuperAdmin"
}
```

If SuperAdmin already exists:
```json
{
  "message": "SuperAdmin already exists and role verified"
}
```

### Initialize Roles
**POST** `/api/account/init-roles`

Creates all system roles including SuperAdmin. No authentication required.

**Response:**
```json
{
  "message": "Roles initialized"
}
```

### Login as SuperAdmin
**POST** `/api/account/login`

**Request Body:**
```json
{
  "email": "admin@cydeztechnologies.com",
  "password": "CydezSuper@2026"
}
```

**Response:**
```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "refreshToken": "base64-encoded-token",
  "userId": "user-guid",
  "email": "admin@cydeztechnologies.com",
  "fullName": "Cydez Technologies",
  "role": "SuperAdmin",
  "storeId": null,
  "branchId": null
}
```

Note: `storeId` and `branchId` are null for SuperAdmin, indicating unrestricted access.

## Technical Implementation

### 1. Role Management
- **File:** `BillingManagementSystem.Application/Services/AccountService.cs`
- **Method:** `InitializeSuperAdminAsync()`
- SuperAdmin role is automatically created if it doesn't exist
- SuperAdmin user is created with predefined credentials
- Email is pre-confirmed

### 2. Authentication
- SuperAdmin can login like any other user
- JWT token includes role claim: `"SuperAdmin"`
- No tenant (StoreId/BranchId) restrictions in token

### 3. Middleware Bypass
- **File:** `BillingManagementSystem.Api/Middleware/TenantMiddleware.cs`
- SuperAdmin bypasses tenant middleware checks
- Tenant context (StoreId/BranchId) is not set for SuperAdmin

### 4. Authorization
All controller endpoints that previously required `Administrator` role now also accept `SuperAdmin`:

```csharp
[Authorize(Roles = "SuperAdmin,Administrator")]
```

This pattern is applied across:
- User management endpoints
- Registration and user creation
- Role changes
- User deletion
- And all administrative functions

### 5. Protection Mechanisms

**Role Change Protection:**
```csharp
// In ChangeUserRoleAsync
if (currentRoles.Contains("SuperAdmin") && email == "admin@cydeztechnologies.com")
{
    return false; // Cannot change SuperAdmin role
}
```

**Login Bypass:**
```csharp
// In LoginAsync
if (role != "SuperAdmin")
{
    // Get tenant information
}
// SuperAdmin skips tenant checks
```

## Setup Instructions

### Initial System Setup (One-Time)

1. **Start the backend API**
2. **Initialize roles:**
   ```bash
   POST http://localhost:5170/api/account/init-roles
   ```

3. **Create SuperAdmin:**
   ```bash
   POST http://localhost:5170/api/account/init-superadmin
   ```

4. **Login as SuperAdmin:**
   ```bash
   POST http://localhost:5170/api/account/login
   Content-Type: application/json

   {
     "email": "admin@cydeztechnologies.com",
     "password": "CydezSuper@2026"
   }
   ```

5. **Use the JWT token** from the login response for all subsequent API calls

## Security Considerations

### Current Implementation
- Credentials are hardcoded in the service layer
- Suitable for development and controlled environments

### Production Recommendations
1. **Change the default password** immediately after first login
2. **Store credentials in secure configuration** (Azure Key Vault, AWS Secrets Manager)
3. **Implement 2FA** for SuperAdmin accounts
4. **Add audit logging** for all SuperAdmin actions
5. **Restrict SuperAdmin access** to specific IP ranges
6. **Regular security audits** of SuperAdmin activities

## Usage Examples

### View All Users Across All Stores
```bash
GET http://localhost:5170/api/account/users
Authorization: Bearer <superadmin-jwt-token>
```

### Create Administrator for Any Store
```bash
POST http://localhost:5170/api/account/create-admin-manager
Authorization: Bearer <superadmin-jwt-token>
Content-Type: application/json

{
  "email": "store1.admin@example.com",
  "password": "SecurePass123!",
  "fullName": "Store 1 Admin",
  "phone": "+1234567890",
  "role": "Administrator"
}
```

### Access Any Store's Data
SuperAdmin can access reports, invoices, purchases, inventory, etc., across all stores without any tenant restrictions.

## Troubleshooting

### Issue: Cannot login as SuperAdmin
**Solution:** Run the init-superadmin endpoint first

### Issue: "Invalid credentials" error
**Solution:** Verify you're using the exact credentials:
- Email: `admin@cydeztechnologies.com`
- Password: `CydezSuper@2026`

### Issue: SuperAdmin role not found
**Solution:** Run init-roles endpoint to create all roles

### Issue: Access denied to certain endpoints
**Solution:** Verify the JWT token contains `"role": "SuperAdmin"` claim

## System Roles Summary

| Role | Access Level | Tenant Restrictions | Use Case |
|------|--------------|---------------------|----------|
| **SuperAdmin** | All stores & branches | None | Cydez Technologies oversight |
| **Administrator** | Single store, all branches | Store-level | Store owner/manager |
| **Manager** | Single branch | Branch-level | Branch manager |
| **Staff** | Single branch | Branch-level | Store employees |

## Files Modified

1. `BillingManagementSystem.Application/Services/AccountService.cs`
   - Added `InitializeSuperAdminAsync()` method
   - Updated `EnsureRolesAsync()` to include SuperAdmin
   - Updated role validation across all methods
   - Added SuperAdmin bypass in `LoginAsync()`

2. `BillingManagementSystem.Application/Services/Interfaces/IAccountService.cs`
   - Added `InitializeSuperAdminAsync()` interface method

3. `BillingManagementSystem.Api/Controllers/AccountController.cs`
   - Added `InitSuperAdmin()` endpoint
   - Updated all `[Authorize]` attributes to include SuperAdmin

4. `BillingManagementSystem.Api/Middleware/TenantMiddleware.cs`
   - Added SuperAdmin bypass logic

## Support
For questions or issues related to SuperAdmin functionality, contact the development team at Cydez Technologies.
