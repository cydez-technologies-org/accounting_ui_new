namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IWhatsAppSender
    {
        /// <param name="countryCode">ISO 3166-1 alpha-2 e.g. "IN", "AE". Defaults to "IN".</param>
        Task<bool> SendOtpAsync(string phoneNumber, string userName, string otp, string? countryCode = null);
    }
}
