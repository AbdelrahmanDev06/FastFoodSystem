IF DB_ID(N'SmashHouseDB') IS NULL
    CREATE DATABASE SmashHouseDB;
GO

USE SmashHouseDB;
GO

IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
CREATE TABLE Categories
(
    CategoryID   INT IDENTITY(1,1) PRIMARY KEY,
    CategoryName NVARCHAR(50) NOT NULL UNIQUE
);
GO

IF OBJECT_ID(N'dbo.MenuItems', N'U') IS NULL
CREATE TABLE MenuItems
(
    ItemID     INT IDENTITY(1,1) PRIMARY KEY,
    ItemName   NVARCHAR(100) NOT NULL UNIQUE,
    Price      DECIMAL(10,2) NOT NULL CHECK (Price > 0),
    CategoryID INT NOT NULL
        CONSTRAINT FK_MenuItems_Categories REFERENCES Categories(CategoryID),
    Available  BIT NOT NULL DEFAULT 1
);
GO

IF OBJECT_ID(N'dbo.AddOns', N'U') IS NULL
CREATE TABLE AddOns
(
    AddOnID   INT IDENTITY(1,1) PRIMARY KEY,
    AddOnName NVARCHAR(50) NOT NULL UNIQUE,
    Price     DECIMAL(10,2) NOT NULL CHECK (Price > 0)
);
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE Users
(
    UserID   INT IDENTITY(1,1) PRIMARY KEY,
    UserName NVARCHAR(50) NOT NULL UNIQUE,
    Password NVARCHAR(50) NOT NULL,
    Role     NVARCHAR(20) NOT NULL CHECK (Role IN (N'Admin', N'Cashier', N'Chef'))
);
GO

IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
CREATE TABLE Orders
(
    OrderID   INT IDENTITY(100,1) PRIMARY KEY,
    OrderDate DATETIME NOT NULL DEFAULT GETDATE(),
    Payment   NVARCHAR(10) NOT NULL CHECK (Payment IN (N'Cash', N'Card')),
    Status    NVARCHAR(10) NOT NULL DEFAULT N'Paid' CHECK (Status IN (N'Paid', N'Voided'))
);
GO

IF OBJECT_ID(N'dbo.OrderLines', N'U') IS NULL
CREATE TABLE OrderLines
(
    LineID      INT IDENTITY(1,1) PRIMARY KEY,
    OrderID     INT NOT NULL
        CONSTRAINT FK_OrderLines_Orders REFERENCES Orders(OrderID) ON DELETE CASCADE,
    ItemID      INT NOT NULL
        CONSTRAINT FK_OrderLines_MenuItems REFERENCES MenuItems(ItemID),
    Qty         INT NOT NULL CHECK (Qty BETWEEN 1 AND 99),
    UnitPrice   DECIMAL(10,2) NOT NULL,
    ExtrasText  NVARCHAR(200) NULL,
    ExtrasPrice DECIMAL(10,2) NOT NULL DEFAULT 0
);
GO

IF OBJECT_ID(N'dbo.KitchenTickets', N'U') IS NULL
CREATE TABLE KitchenTickets
(
    OrderID    INT NOT NULL PRIMARY KEY
        CONSTRAINT FK_KitchenTickets_Orders REFERENCES Orders(OrderID) ON DELETE CASCADE,
    CreatedAt  DATETIME NOT NULL DEFAULT GETDATE(),
    TicketText NVARCHAR(MAX) NOT NULL
);
GO

IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
CREATE TABLE AuditLog
(
    LogID      INT IDENTITY(1,1) PRIMARY KEY,
    ActionText NVARCHAR(200) NOT NULL,
    UserName   NVARCHAR(50) NULL,
    ActionDate DATETIME NOT NULL DEFAULT GETDATE()
);
GO

IF NOT EXISTS (SELECT 1 FROM Categories)
BEGIN
    SET IDENTITY_INSERT Categories ON;
    INSERT INTO Categories (CategoryID, CategoryName) VALUES
        (1, N'Burgers'), (2, N'Sides'), (3, N'Drinks'), (4, N'Desserts');
    SET IDENTITY_INSERT Categories OFF;
END
GO

IF NOT EXISTS (SELECT 1 FROM MenuItems)
BEGIN
    SET IDENTITY_INSERT MenuItems ON;
    INSERT INTO MenuItems (ItemID, ItemName, Price, CategoryID, Available) VALUES
        (1, N'Cheese Burger', 60.00, 1, 1),
        (2, N'Double Burger', 85.00, 1, 1),
        (3, N'Chicken Burger', 65.00, 1, 1),
        (4, N'Crispy Chicken', 70.00, 1, 1),
        (5, N'French Fries', 25.00, 2, 1),
        (6, N'Onion Rings', 30.00, 2, 1),
        (7, N'Coleslaw', 18.00, 2, 1),
        (8, N'Cola', 15.00, 3, 1),
        (9, N'Orange Juice', 20.00, 3, 1),
        (10, N'Water', 8.00, 3, 1),
        (11, N'Ice Cream', 22.00, 4, 0),
        (12, N'Brownie', 28.00, 4, 1);
    SET IDENTITY_INSERT MenuItems OFF;
END
GO

IF NOT EXISTS (SELECT 1 FROM AddOns)
BEGIN
    INSERT INTO AddOns (AddOnName, Price) VALUES
        (N'Bacon', 12.00),
        (N'Extra cheese', 10.00),
        (N'Extra sauce', 5.00),
        (N'Large size', 15.00);
END
GO

IF NOT EXISTS (SELECT 1 FROM Users)
BEGIN
    INSERT INTO Users (UserName, Password, Role) VALUES
        (N'admin',   N'admin123',   N'Admin'),
        (N'cash',    N'cash123',    N'Cashier'),
        (N'kitchen', N'kitchen123', N'Chef');
END
GO

IF NOT EXISTS (SELECT 1 FROM Orders)
BEGIN
    DECLARE @Today DATETIME = CAST(CAST(GETDATE() AS DATE) AS DATETIME);

    SET IDENTITY_INSERT Orders ON;
    INSERT INTO Orders (OrderID, OrderDate, Payment, Status) VALUES
        (100, DATEADD(MINUTE, 811, DATEADD(DAY, -13, @Today)), N'Cash', N'Paid'),
        (101, DATEADD(MINUTE, 827, DATEADD(DAY, -13, @Today)), N'Card', N'Paid'),
        (102, DATEADD(MINUTE, 857, DATEADD(DAY, -13, @Today)), N'Card', N'Paid'),
        (103, DATEADD(MINUTE, 986, DATEADD(DAY, -13, @Today)), N'Cash', N'Paid'),
        (104, DATEADD(MINUTE, 1000, DATEADD(DAY, -13, @Today)), N'Cash', N'Voided'),
        (105, DATEADD(MINUTE, 1051, DATEADD(DAY, -13, @Today)), N'Cash', N'Paid'),
        (106, DATEADD(MINUTE, 1111, DATEADD(DAY, -13, @Today)), N'Cash', N'Paid'),
        (107, DATEADD(MINUTE, 661, DATEADD(DAY, -12, @Today)), N'Cash', N'Paid'),
        (108, DATEADD(MINUTE, 771, DATEADD(DAY, -12, @Today)), N'Card', N'Paid'),
        (109, DATEADD(MINUTE, 782, DATEADD(DAY, -12, @Today)), N'Cash', N'Paid'),
        (110, DATEADD(MINUTE, 880, DATEADD(DAY, -12, @Today)), N'Card', N'Paid'),
        (111, DATEADD(MINUTE, 1026, DATEADD(DAY, -12, @Today)), N'Cash', N'Paid'),
        (112, DATEADD(MINUTE, 1178, DATEADD(DAY, -12, @Today)), N'Card', N'Paid'),
        (113, DATEADD(MINUTE, 854, DATEADD(DAY, -11, @Today)), N'Card', N'Paid'),
        (114, DATEADD(MINUTE, 926, DATEADD(DAY, -11, @Today)), N'Card', N'Paid'),
        (115, DATEADD(MINUTE, 937, DATEADD(DAY, -11, @Today)), N'Card', N'Paid'),
        (116, DATEADD(MINUTE, 1106, DATEADD(DAY, -11, @Today)), N'Cash', N'Paid'),
        (117, DATEADD(MINUTE, 1302, DATEADD(DAY, -11, @Today)), N'Card', N'Paid'),
        (118, DATEADD(MINUTE, 674, DATEADD(DAY, -10, @Today)), N'Cash', N'Paid'),
        (119, DATEADD(MINUTE, 687, DATEADD(DAY, -10, @Today)), N'Card', N'Paid'),
        (120, DATEADD(MINUTE, 747, DATEADD(DAY, -10, @Today)), N'Card', N'Paid'),
        (121, DATEADD(MINUTE, 929, DATEADD(DAY, -10, @Today)), N'Cash', N'Paid'),
        (122, DATEADD(MINUTE, 1142, DATEADD(DAY, -10, @Today)), N'Cash', N'Paid'),
        (123, DATEADD(MINUTE, 760, DATEADD(DAY, -9, @Today)), N'Cash', N'Paid'),
        (124, DATEADD(MINUTE, 1004, DATEADD(DAY, -9, @Today)), N'Cash', N'Paid'),
        (125, DATEADD(MINUTE, 1115, DATEADD(DAY, -9, @Today)), N'Cash', N'Paid'),
        (126, DATEADD(MINUTE, 1282, DATEADD(DAY, -9, @Today)), N'Cash', N'Paid'),
        (127, DATEADD(MINUTE, 1301, DATEADD(DAY, -9, @Today)), N'Cash', N'Paid'),
        (128, DATEADD(MINUTE, 776, DATEADD(DAY, -8, @Today)), N'Cash', N'Paid'),
        (129, DATEADD(MINUTE, 1075, DATEADD(DAY, -8, @Today)), N'Card', N'Paid'),
        (130, DATEADD(MINUTE, 1089, DATEADD(DAY, -8, @Today)), N'Card', N'Paid'),
        (131, DATEADD(MINUTE, 1185, DATEADD(DAY, -8, @Today)), N'Card', N'Paid'),
        (132, DATEADD(MINUTE, 1186, DATEADD(DAY, -8, @Today)), N'Card', N'Paid'),
        (133, DATEADD(MINUTE, 1228, DATEADD(DAY, -8, @Today)), N'Cash', N'Paid'),
        (134, DATEADD(MINUTE, 678, DATEADD(DAY, -7, @Today)), N'Card', N'Paid'),
        (135, DATEADD(MINUTE, 803, DATEADD(DAY, -7, @Today)), N'Card', N'Paid'),
        (136, DATEADD(MINUTE, 816, DATEADD(DAY, -7, @Today)), N'Card', N'Paid'),
        (137, DATEADD(MINUTE, 915, DATEADD(DAY, -7, @Today)), N'Card', N'Paid'),
        (138, DATEADD(MINUTE, 961, DATEADD(DAY, -7, @Today)), N'Cash', N'Paid'),
        (139, DATEADD(MINUTE, 1192, DATEADD(DAY, -7, @Today)), N'Card', N'Voided'),
        (140, DATEADD(MINUTE, 1199, DATEADD(DAY, -7, @Today)), N'Cash', N'Paid'),
        (141, DATEADD(MINUTE, 1221, DATEADD(DAY, -7, @Today)), N'Cash', N'Paid'),
        (142, DATEADD(MINUTE, 1227, DATEADD(DAY, -7, @Today)), N'Cash', N'Paid'),
        (143, DATEADD(MINUTE, 678, DATEADD(DAY, -6, @Today)), N'Card', N'Paid'),
        (144, DATEADD(MINUTE, 885, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (145, DATEADD(MINUTE, 903, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (146, DATEADD(MINUTE, 991, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (147, DATEADD(MINUTE, 1123, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (148, DATEADD(MINUTE, 1166, DATEADD(DAY, -6, @Today)), N'Card', N'Paid'),
        (149, DATEADD(MINUTE, 1167, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (150, DATEADD(MINUTE, 1212, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (151, DATEADD(MINUTE, 1231, DATEADD(DAY, -6, @Today)), N'Card', N'Paid'),
        (152, DATEADD(MINUTE, 1309, DATEADD(DAY, -6, @Today)), N'Cash', N'Paid'),
        (153, DATEADD(MINUTE, 772, DATEADD(DAY, -5, @Today)), N'Cash', N'Paid'),
        (154, DATEADD(MINUTE, 813, DATEADD(DAY, -5, @Today)), N'Card', N'Paid'),
        (155, DATEADD(MINUTE, 863, DATEADD(DAY, -5, @Today)), N'Cash', N'Paid'),
        (156, DATEADD(MINUTE, 901, DATEADD(DAY, -5, @Today)), N'Cash', N'Paid'),
        (157, DATEADD(MINUTE, 1001, DATEADD(DAY, -5, @Today)), N'Card', N'Paid'),
        (158, DATEADD(MINUTE, 1039, DATEADD(DAY, -5, @Today)), N'Card', N'Paid'),
        (159, DATEADD(MINUTE, 1156, DATEADD(DAY, -5, @Today)), N'Cash', N'Paid'),
        (160, DATEADD(MINUTE, 1293, DATEADD(DAY, -5, @Today)), N'Card', N'Paid'),
        (161, DATEADD(MINUTE, 700, DATEADD(DAY, -4, @Today)), N'Card', N'Paid'),
        (162, DATEADD(MINUTE, 913, DATEADD(DAY, -4, @Today)), N'Cash', N'Paid'),
        (163, DATEADD(MINUTE, 1050, DATEADD(DAY, -4, @Today)), N'Card', N'Paid'),
        (164, DATEADD(MINUTE, 1054, DATEADD(DAY, -4, @Today)), N'Cash', N'Paid'),
        (165, DATEADD(MINUTE, 1184, DATEADD(DAY, -4, @Today)), N'Card', N'Paid'),
        (166, DATEADD(MINUTE, 1222, DATEADD(DAY, -4, @Today)), N'Card', N'Paid'),
        (167, DATEADD(MINUTE, 847, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (168, DATEADD(MINUTE, 886, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (169, DATEADD(MINUTE, 944, DATEADD(DAY, -3, @Today)), N'Card', N'Paid'),
        (170, DATEADD(MINUTE, 951, DATEADD(DAY, -3, @Today)), N'Card', N'Paid'),
        (171, DATEADD(MINUTE, 961, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (172, DATEADD(MINUTE, 1091, DATEADD(DAY, -3, @Today)), N'Card', N'Paid'),
        (173, DATEADD(MINUTE, 1125, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (174, DATEADD(MINUTE, 1265, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (175, DATEADD(MINUTE, 1289, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (176, DATEADD(MINUTE, 1315, DATEADD(DAY, -3, @Today)), N'Cash', N'Paid'),
        (177, DATEADD(MINUTE, 696, DATEADD(DAY, -2, @Today)), N'Cash', N'Paid'),
        (178, DATEADD(MINUTE, 892, DATEADD(DAY, -2, @Today)), N'Cash', N'Paid'),
        (179, DATEADD(MINUTE, 1019, DATEADD(DAY, -2, @Today)), N'Card', N'Paid'),
        (180, DATEADD(MINUTE, 1067, DATEADD(DAY, -2, @Today)), N'Cash', N'Paid'),
        (181, DATEADD(MINUTE, 1095, DATEADD(DAY, -2, @Today)), N'Card', N'Paid'),
        (182, DATEADD(MINUTE, 1136, DATEADD(DAY, -2, @Today)), N'Cash', N'Paid'),
        (183, DATEADD(MINUTE, 692, DATEADD(DAY, -1, @Today)), N'Cash', N'Paid'),
        (184, DATEADD(MINUTE, 761, DATEADD(DAY, -1, @Today)), N'Card', N'Paid'),
        (185, DATEADD(MINUTE, 839, DATEADD(DAY, -1, @Today)), N'Card', N'Paid'),
        (186, DATEADD(MINUTE, 895, DATEADD(DAY, -1, @Today)), N'Cash', N'Paid'),
        (187, DATEADD(MINUTE, 909, DATEADD(DAY, -1, @Today)), N'Cash', N'Paid'),
        (188, DATEADD(MINUTE, 1061, DATEADD(DAY, -1, @Today)), N'Card', N'Paid'),
        (189, DATEADD(MINUTE, 1156, DATEADD(DAY, -1, @Today)), N'Card', N'Paid'),
        (190, DATEADD(MINUTE, 1161, DATEADD(DAY, -1, @Today)), N'Card', N'Paid'),
        (191, DATEADD(MINUTE, 1259, DATEADD(DAY, -1, @Today)), N'Cash', N'Paid'),
        (192, DATEADD(MINUTE, 1308, DATEADD(DAY, -1, @Today)), N'Card', N'Paid');
    SET IDENTITY_INSERT Orders OFF;

    INSERT INTO OrderLines (OrderID, ItemID, Qty, UnitPrice, ExtrasText, ExtrasPrice) VALUES
        (100, 1, 2, 60.00, NULL, 0.00),
        (100, 5, 1, 25.00, NULL, 0.00),
        (101, 2, 2, 85.00, N'Extra cheese', 10.00),
        (102, 1, 2, 60.00, N'Extra sauce', 5.00),
        (103, 8, 2, 15.00, NULL, 0.00),
        (104, 3, 3, 65.00, NULL, 0.00),
        (105, 2, 1, 85.00, NULL, 0.00),
        (106, 2, 1, 85.00, NULL, 0.00),
        (106, 2, 1, 85.00, N'Extra cheese', 10.00),
        (106, 8, 3, 15.00, NULL, 0.00),
        (107, 5, 1, 25.00, NULL, 0.00),
        (108, 4, 1, 70.00, NULL, 0.00),
        (108, 8, 2, 15.00, NULL, 0.00),
        (109, 4, 1, 70.00, N'Extra sauce', 5.00),
        (110, 3, 1, 65.00, NULL, 0.00),
        (111, 1, 2, 60.00, NULL, 0.00),
        (112, 2, 2, 85.00, NULL, 0.00),
        (112, 8, 3, 15.00, NULL, 0.00),
        (113, 9, 2, 20.00, NULL, 0.00),
        (113, 12, 3, 28.00, NULL, 0.00),
        (113, 8, 1, 15.00, NULL, 0.00),
        (114, 1, 2, 60.00, NULL, 0.00),
        (114, 4, 2, 70.00, NULL, 0.00),
        (114, 3, 1, 65.00, N'Extra sauce', 5.00),
        (115, 12, 2, 28.00, NULL, 0.00),
        (115, 6, 3, 30.00, NULL, 0.00),
        (115, 8, 2, 15.00, NULL, 0.00),
        (116, 6, 1, 30.00, NULL, 0.00),
        (116, 2, 1, 85.00, NULL, 0.00),
        (117, 10, 2, 8.00, NULL, 0.00),
        (117, 2, 3, 85.00, NULL, 0.00),
        (118, 5, 2, 25.00, NULL, 0.00),
        (119, 5, 3, 25.00, NULL, 0.00),
        (120, 6, 3, 30.00, NULL, 0.00),
        (120, 1, 2, 60.00, NULL, 0.00),
        (121, 5, 3, 25.00, NULL, 0.00),
        (121, 8, 2, 15.00, NULL, 0.00),
        (121, 6, 1, 30.00, NULL, 0.00),
        (122, 12, 3, 28.00, NULL, 0.00),
        (123, 3, 3, 65.00, N'Extra sauce', 5.00),
        (124, 3, 1, 65.00, N'Large size', 15.00),
        (124, 8, 2, 15.00, NULL, 0.00),
        (124, 8, 1, 15.00, NULL, 0.00),
        (125, 1, 2, 60.00, NULL, 0.00),
        (125, 10, 1, 8.00, NULL, 0.00),
        (125, 5, 3, 25.00, NULL, 0.00),
        (126, 7, 1, 18.00, NULL, 0.00),
        (126, 3, 3, 65.00, NULL, 0.00),
        (126, 3, 1, 65.00, NULL, 0.00),
        (127, 9, 2, 20.00, NULL, 0.00),
        (127, 8, 2, 15.00, NULL, 0.00),
        (127, 2, 1, 85.00, NULL, 0.00),
        (128, 12, 3, 28.00, NULL, 0.00),
        (128, 4, 3, 70.00, NULL, 0.00),
        (128, 1, 2, 60.00, NULL, 0.00),
        (129, 6, 3, 30.00, NULL, 0.00),
        (129, 1, 2, 60.00, NULL, 0.00),
        (129, 2, 1, 85.00, NULL, 0.00),
        (130, 5, 3, 25.00, NULL, 0.00),
        (130, 1, 2, 60.00, N'Extra sauce', 5.00),
        (130, 8, 1, 15.00, NULL, 0.00),
        (131, 8, 3, 15.00, NULL, 0.00),
        (131, 1, 2, 60.00, N'Large size', 15.00),
        (131, 1, 1, 60.00, NULL, 0.00),
        (132, 1, 3, 60.00, NULL, 0.00),
        (132, 1, 3, 60.00, NULL, 0.00),
        (132, 8, 1, 15.00, NULL, 0.00),
        (133, 7, 1, 18.00, NULL, 0.00),
        (133, 1, 1, 60.00, NULL, 0.00),
        (133, 7, 2, 18.00, NULL, 0.00),
        (134, 4, 1, 70.00, NULL, 0.00),
        (134, 1, 2, 60.00, NULL, 0.00),
        (134, 5, 3, 25.00, NULL, 0.00),
        (135, 6, 3, 30.00, NULL, 0.00),
        (135, 5, 3, 25.00, NULL, 0.00),
        (135, 2, 3, 85.00, NULL, 0.00),
        (136, 12, 2, 28.00, NULL, 0.00),
        (136, 5, 1, 25.00, NULL, 0.00),
        (136, 8, 3, 15.00, NULL, 0.00),
        (137, 9, 2, 20.00, NULL, 0.00),
        (138, 1, 3, 60.00, NULL, 0.00),
        (139, 12, 3, 28.00, NULL, 0.00),
        (139, 8, 3, 15.00, NULL, 0.00),
        (139, 5, 2, 25.00, NULL, 0.00),
        (140, 2, 1, 85.00, NULL, 0.00),
        (140, 5, 3, 25.00, NULL, 0.00),
        (141, 5, 2, 25.00, NULL, 0.00),
        (141, 8, 1, 15.00, NULL, 0.00),
        (142, 1, 2, 60.00, NULL, 0.00),
        (142, 7, 2, 18.00, NULL, 0.00),
        (142, 8, 2, 15.00, NULL, 0.00),
        (143, 5, 2, 25.00, NULL, 0.00),
        (144, 1, 3, 60.00, NULL, 0.00),
        (145, 8, 3, 15.00, NULL, 0.00),
        (145, 12, 2, 28.00, NULL, 0.00),
        (145, 5, 2, 25.00, NULL, 0.00),
        (146, 7, 2, 18.00, NULL, 0.00),
        (147, 2, 1, 85.00, NULL, 0.00),
        (148, 10, 2, 8.00, NULL, 0.00),
        (148, 8, 1, 15.00, NULL, 0.00),
        (149, 5, 2, 25.00, NULL, 0.00),
        (149, 1, 3, 60.00, NULL, 0.00),
        (150, 1, 2, 60.00, NULL, 0.00),
        (151, 1, 2, 60.00, N'Large size', 15.00),
        (151, 3, 3, 65.00, N'Extra cheese', 10.00),
        (151, 8, 1, 15.00, NULL, 0.00),
        (152, 8, 2, 15.00, NULL, 0.00),
        (152, 3, 3, 65.00, NULL, 0.00),
        (152, 7, 3, 18.00, NULL, 0.00),
        (153, 1, 2, 60.00, NULL, 0.00),
        (153, 5, 2, 25.00, NULL, 0.00),
        (154, 4, 1, 70.00, NULL, 0.00),
        (154, 1, 1, 60.00, N'Large size', 15.00),
        (155, 9, 1, 20.00, NULL, 0.00),
        (155, 1, 3, 60.00, NULL, 0.00),
        (155, 1, 2, 60.00, NULL, 0.00),
        (156, 4, 1, 70.00, NULL, 0.00),
        (157, 1, 3, 60.00, NULL, 0.00),
        (157, 12, 2, 28.00, NULL, 0.00),
        (157, 7, 1, 18.00, NULL, 0.00),
        (158, 5, 3, 25.00, NULL, 0.00),
        (158, 5, 1, 25.00, NULL, 0.00),
        (159, 7, 3, 18.00, NULL, 0.00),
        (159, 2, 3, 85.00, NULL, 0.00),
        (160, 1, 3, 60.00, NULL, 0.00),
        (160, 1, 2, 60.00, N'Extra cheese', 10.00),
        (161, 1, 2, 60.00, N'Extra cheese', 10.00),
        (161, 6, 1, 30.00, NULL, 0.00),
        (161, 2, 3, 85.00, NULL, 0.00),
        (162, 1, 2, 60.00, NULL, 0.00),
        (162, 5, 2, 25.00, NULL, 0.00),
        (162, 7, 1, 18.00, NULL, 0.00),
        (163, 7, 2, 18.00, NULL, 0.00),
        (163, 12, 3, 28.00, NULL, 0.00),
        (164, 5, 1, 25.00, NULL, 0.00),
        (165, 5, 2, 25.00, NULL, 0.00),
        (165, 3, 1, 65.00, NULL, 0.00),
        (166, 4, 1, 70.00, N'Bacon', 12.00),
        (166, 5, 2, 25.00, NULL, 0.00),
        (166, 2, 1, 85.00, NULL, 0.00),
        (167, 1, 3, 60.00, N'Extra cheese', 10.00),
        (167, 1, 2, 60.00, NULL, 0.00),
        (168, 8, 1, 15.00, NULL, 0.00),
        (168, 5, 1, 25.00, NULL, 0.00),
        (169, 6, 1, 30.00, NULL, 0.00),
        (169, 4, 2, 70.00, NULL, 0.00),
        (169, 9, 1, 20.00, NULL, 0.00),
        (170, 4, 2, 70.00, NULL, 0.00),
        (171, 10, 3, 8.00, NULL, 0.00),
        (171, 8, 3, 15.00, NULL, 0.00),
        (172, 3, 2, 65.00, NULL, 0.00),
        (173, 1, 3, 60.00, NULL, 0.00),
        (174, 6, 3, 30.00, NULL, 0.00),
        (174, 8, 2, 15.00, NULL, 0.00),
        (175, 9, 1, 20.00, NULL, 0.00),
        (175, 4, 3, 70.00, NULL, 0.00),
        (176, 8, 1, 15.00, NULL, 0.00),
        (177, 9, 2, 20.00, NULL, 0.00),
        (177, 1, 2, 60.00, NULL, 0.00),
        (178, 10, 2, 8.00, NULL, 0.00),
        (178, 5, 1, 25.00, NULL, 0.00),
        (179, 8, 1, 15.00, NULL, 0.00),
        (180, 6, 1, 30.00, NULL, 0.00),
        (181, 2, 3, 85.00, NULL, 0.00),
        (181, 7, 3, 18.00, NULL, 0.00),
        (182, 7, 2, 18.00, NULL, 0.00),
        (182, 8, 3, 15.00, NULL, 0.00),
        (183, 6, 2, 30.00, NULL, 0.00),
        (183, 12, 1, 28.00, NULL, 0.00),
        (183, 8, 3, 15.00, NULL, 0.00),
        (184, 1, 3, 60.00, N'Extra sauce', 5.00),
        (185, 12, 3, 28.00, NULL, 0.00),
        (185, 1, 3, 60.00, NULL, 0.00),
        (185, 1, 2, 60.00, N'Extra sauce', 5.00),
        (186, 7, 3, 18.00, NULL, 0.00),
        (186, 2, 1, 85.00, N'Large size', 15.00),
        (186, 5, 3, 25.00, NULL, 0.00),
        (187, 6, 3, 30.00, NULL, 0.00),
        (188, 2, 1, 85.00, NULL, 0.00),
        (188, 1, 2, 60.00, NULL, 0.00),
        (188, 8, 1, 15.00, NULL, 0.00),
        (189, 8, 1, 15.00, NULL, 0.00),
        (189, 1, 1, 60.00, NULL, 0.00),
        (189, 5, 2, 25.00, NULL, 0.00),
        (190, 8, 2, 15.00, NULL, 0.00),
        (191, 4, 2, 70.00, N'Large size', 15.00),
        (191, 12, 3, 28.00, NULL, 0.00),
        (192, 12, 2, 28.00, NULL, 0.00),
        (192, 8, 2, 15.00, NULL, 0.00),
        (192, 1, 1, 60.00, NULL, 0.00);
END
GO

IF NOT EXISTS (SELECT 1 FROM KitchenTickets)
BEGIN
    INSERT INTO KitchenTickets (OrderID, CreatedAt, TicketText) VALUES
        (190, DATEADD(MINUTE, -9, GETDATE()), N'2 x Cola'),
        (191, DATEADD(MINUTE, -6, GETDATE()), N'2 x Crispy Chicken' + NCHAR(13) + NCHAR(10) + N'   + Large size' + NCHAR(13) + NCHAR(10) + N'3 x Brownie'),
        (192, DATEADD(MINUTE, -3, GETDATE()), N'2 x Brownie' + NCHAR(13) + NCHAR(10) + N'2 x Cola' + NCHAR(13) + NCHAR(10) + N'1 x Cheese Burger');
END
GO

IF NOT EXISTS (SELECT 1 FROM AuditLog)
    INSERT INTO AuditLog (ActionText, UserName) VALUES (N'Database created and sample data loaded', N'system');
GO
