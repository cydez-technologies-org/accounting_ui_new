using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class Interface360GlobalPrivacyPolicyController : ControllerBase
    {
        /// <summary>
        /// Returns the privacy policy for Interface 360 Global as HTML (public, no auth required).
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public ContentResult Get()
        {
            var html = @"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>Privacy Policy - Interface 360 Global</title>
    <style>
        * { margin: 0; padding: 0; box-sizing: border-box; }
        body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; line-height: 1.7; color: #333; background-color: #f9f9f9; padding: 20px; }
        .container { max-width: 900px; margin: 0 auto; background: #fff; padding: 40px 50px; border-radius: 8px; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }
        h1 { font-size: 28px; color: #1a1a2e; margin-bottom: 5px; }
        .last-updated { color: #666; font-size: 14px; margin-bottom: 30px; display: block; }
        .company-intro { color: #555; margin-bottom: 25px; font-size: 15px; }
        h2 { font-size: 20px; color: #1a1a2e; margin-top: 30px; margin-bottom: 12px; border-bottom: 2px solid #e8e8e8; padding-bottom: 6px; }
        h3 { font-size: 16px; color: #444; margin-top: 15px; margin-bottom: 8px; }
        ul { margin-left: 25px; margin-bottom: 12px; }
        li { margin-bottom: 6px; font-size: 15px; color: #555; }
        p { margin-bottom: 10px; font-size: 15px; color: #555; }
        a { color: #2563eb; text-decoration: none; }
        a:hover { text-decoration: underline; }
        .contact-info { background: #f0f4ff; padding: 20px; border-radius: 6px; margin-top: 15px; }
        .contact-info p { margin-bottom: 5px; }
    </style>
</head>
<body>
    <div class=""container"">
        <h1>Privacy Policy for Interface 360 Global</h1>
        <span class=""last-updated"">Last Updated: February 17, 2026</span>
        <p class=""company-intro"">Interface Technologies (&ldquo;we,&rdquo; &ldquo;our,&rdquo; or &ldquo;us&rdquo;) operates the Interface 360 Global mobile application (the &ldquo;App&rdquo;). This Privacy Policy explains how we collect, use, and protect your information.</p>

        <h2>1. Information We Collect</h2>

        <h3>Account Information (Required)</h3>
        <ul>
            <li>Name</li>
            <li>Email address</li>
            <li>Password (stored securely with encryption)</li>
        </ul>

        <h3>Business Data (User-Provided)</h3>
        <ul>
            <li>Customer names, addresses, and phone numbers</li>
            <li>Vendor names, addresses, and phone numbers</li>
            <li>Product/item details and images</li>
            <li>Sales invoices, purchase entries, and financial records</li>
            <li>Company settings and branding (logo)</li>
        </ul>

        <h3>Device Permissions</h3>
        <ul>
            <li><strong>Camera:</strong> Used to capture product images and company logos. Photos are uploaded to our servers for use within the app.</li>
            <li><strong>Bluetooth:</strong> Used to connect to thermal printers for receipt printing. No Bluetooth data is stored or transmitted.</li>
            <li><strong>Location:</strong> Required by Android for Bluetooth device scanning only. We do not track, store, or share your location.</li>
            <li><strong>Storage:</strong> Used to save generated PDF invoices and Excel reports to your device.</li>
        </ul>

        <h2>2. How We Use Your Information</h2>
        <p>We use the collected information solely to:</p>
        <ul>
            <li>Provide and maintain the App&rsquo;s functionality</li>
            <li>Manage your account and authenticate your identity</li>
            <li>Store and process your business data (invoices, inventory, reports)</li>
            <li>Generate PDF/Excel reports and thermal printer receipts</li>
            <li>Enable payment processing through third-party services (Razorpay)</li>
        </ul>

        <h2>3. Data Sharing</h2>
        <p>We do not sell, trade, or share your personal data with third parties, except:</p>
        <ul>
            <li><strong>Razorpay:</strong> Payment processing is handled by Razorpay. Their privacy policy applies to payment transactions. Visit: <a href=""https://razorpay.com/privacy/"" target=""_blank"">https://razorpay.com/privacy/</a></li>
            <li><strong>Legal Requirements:</strong> We may disclose data if required by law or to protect our legal rights.</li>
        </ul>

        <h2>4. Data Security</h2>
        <ul>
            <li>All data is transmitted over HTTPS (encrypted in transit)</li>
            <li>Passwords and authentication tokens are stored securely using encrypted storage on your device</li>
            <li>Access to your data requires authentication via email and password</li>
        </ul>

        <h2>5. Data Retention</h2>
        <ul>
            <li>Your data is retained as long as your account is active</li>
            <li>You may request deletion of your account and all associated data at any time</li>
            <li>Upon account deletion, all your data will be permanently removed from our servers within 30 days</li>
        </ul>

        <h2>6. Account Deletion</h2>
        <p>You can request deletion of your account and associated data by:</p>
        <ul>
            <li>Contacting us at <a href=""mailto:support@interface360.in"">support@interface360.in</a></li>
            <li>Using the account deletion request form provided on our website</li>
        </ul>
        <p>Upon receiving your request, we will delete your account and all associated business data within 30 days.</p>

        <h2>7. Children&rsquo;s Privacy</h2>
        <p>Interface 360 Global is a business management application designed for users aged 18 and above. We do not knowingly collect data from children under 18. If we discover that we have collected data from a child under 18, we will delete it immediately.</p>

        <h2>8. Third-Party Services</h2>
        <p>The App uses the following third-party services:</p>
        <ul>
            <li><strong>Razorpay</strong> &ndash; for payment processing (<a href=""https://razorpay.com/privacy/"" target=""_blank"">https://razorpay.com/privacy/</a>)</li>
            <li><strong>Google Fonts</strong> &ndash; for typography (<a href=""https://policies.google.com/privacy"" target=""_blank"">https://policies.google.com/privacy</a>)</li>
        </ul>

        <h2>9. Changes to This Policy</h2>
        <p>We may update this Privacy Policy from time to time. Any changes will be posted within the App and on our website. Continued use of the App after changes constitutes acceptance of the updated policy.</p>

        <h2>10. Contact Us</h2>
        <p>If you have any questions about this Privacy Policy, please contact us:</p>
        <div class=""contact-info"">
            <p><strong>Email:</strong> <a href=""mailto:support@interface360.in"">support@interface360.in</a></p>
            <p><strong>Company:</strong> Interface Technologies</p>
            <p><strong>Location:</strong> Cochin, Kerala, India</p>
        </div>
    </div>
</body>
</html>";

            return new ContentResult
            {
                Content = html,
                ContentType = "text/html",
                StatusCode = 200
            };
        }
    }
}
