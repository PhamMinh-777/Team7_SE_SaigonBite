/* =====================================================================
   UC1 – demo customers for testing Place and Manage Orders
   Run AFTER SaigonBiteDB.sql. Safe to run more than once.

   Login / registration (FR29) is not finished yet, so the app uses these two accounts
   (see "DemoCustomers" in appsettings.json). The password hash is a placeholder:
   these accounts cannot sign in with a password until the shared login module hashes one.
   ===================================================================== */
USE SaigonBiteDB;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LoginName = N'demo.local')
BEGIN
    INSERT dbo.Users (LoginName, PasswordHash, PasswordSalt, DisplayName, UserRole)
    VALUES (N'demo.local', 0x00, 0x00, N'Nguyễn Minh Anh', 'LOCAL');

    INSERT dbo.LocalCustomerProfiles (UserId, Phone, PhoneVerified, DefaultAddress)
    VALUES (SCOPE_IDENTITY(), '0903123456', 1, N'227 Nguyễn Văn Cừ, Phường 4, Quận 5, TP.HCM');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LoginName = N'demo.tourist')
BEGIN
    INSERT dbo.Users (LoginName, PasswordHash, PasswordSalt, DisplayName, UserRole)
    VALUES (N'demo.tourist', 0x00, 0x00, N'Emily Carter', 'TOURIST');

    INSERT dbo.TouristProfiles (UserId, PassportNo, Nationality, Email, EmailVerified, DefaultAddress)
    VALUES (SCOPE_IDENTITY(), 'X1234567', N'United Kingdom', N'emily.carter@example.com', 1,
            N'Lotte Hotel Saigon, Room 1208, 2A-4A Tôn Đức Thắng, Quận 1');
END;
GO

SELECT u.UserId, u.LoginName, u.DisplayName, u.UserRole
FROM dbo.Users u
WHERE u.LoginName IN (N'demo.local', N'demo.tourist');
GO
