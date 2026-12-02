# Smash House POS

Fast food point of sale system - CS 312 project.
C# Windows Forms (.NET 8) + SQL Server LocalDB.

## Run
1. Open `FastFoodPOS.csproj` in Visual Studio 2022.
2. Press F5. The database (SmashHouseDB) is created automatically on first run from `Database/SmashHouse.sql`.

SQL Server LocalDB is required (installed with Visual Studio).

## Accounts
| User | Password | Role |
|---|---|---|
| admin | admin123 | Admin |
| cash | cash123 | Cashier |
| kitchen | kitchen123 | Chef |

## Features
- New order with categories, add-ons and receipt
- Kitchen display
- Order history (void / restore / reprint)
- Menu manager
- Reports with charts (GDI+) and CSV export
- Audit log
