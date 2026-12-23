# Banking & Insurance Portal

A unified Banking and Insurance Management Portal built using React and ASP.NET Core .NET 9.

## Technology Stack

### Frontend
- React
- Vite
- JavaScript
- CSS

### Backend
- ASP.NET Core Web API
- .NET 9
- C#
- SQL Server

## Features

- Secure User Authentication
- Email OTP Authentication
- Google Authenticator Two-Factor Authentication
- Customer Management
- Dashboard and Business KPIs
- Policy Management
- User Management
- Role-Based Access Control

## Application Screenshots

### 1. Login Screen
![Login Screen](screenshots/login-screen.png)

### 2. Two-Factor Authentication
![Two-Factor Authentication](screenshots/two-factor-authentication.png)

### 3. Business Dashboard
![Dashboard](screenshots/dashboard.png)

### 4. Customer Management
![Customer Management](screenshots/customer-management.png)

### 5. Policy Management
![Policy Management](screenshots/policy-management.png)

## Project Structure

- frontend/banking-insurance-ui - React frontend
- backend/BankingInsurance.Api - .NET 9 backend

## System Architecture

The Banking & Insurance Portal follows a layered architecture with React as the frontend, ASP.NET Core Web API as the backend, and SQL Server and Redis as backend infrastructure components.

### Architecture Overview

```text
+--------------------------------------+
|           React Frontend             |
|              Vite                    |
|                                      |
| Dashboard | Customers | Policies     |
| User Management | Authentication     |
+-------------------+------------------+
                    |
                    | HTTP / REST API
                    | JSON
                    v
+--------------------------------------+
|        ASP.NET Core Web API          |
|                .NET 9                |
|                                      |
| Controllers                          |
| Authentication & Authorization       |
| Business Logic                       |
| Repositories                         |
| Policy Document Processing           |
+-------------------+------------------+
                    |
             +------+------+
             |             |
             v             v
+------------------+  +------------------+
|    SQL Server    |  |      Redis       |
|                  |  |                  |
| Customer Data    |  | Configured Cache |
| Policy Data      |  | /Session Support |
| User Data        |  |                  |
+------------------+  +------------------+
```

### Architecture Components

- **Frontend:** React application built with Vite.
- **Backend:** ASP.NET Core Web API targeting .NET 9.
- **Database:** SQL Server for application data.
- **Redis:** Used for configured caching or session-related functionality.
- **Communication:** REST APIs using HTTP and JSON.
- **Authentication:** Email OTP and Google Authenticator-based two-factor authentication.
- **Authorization:** Role-Based Access Control (RBAC).

## Frontend Setup

Navigate to the frontend directory:

    cd frontend/banking-insurance-ui

Install dependencies:

    npm install

Run the application:

    npm run dev

## Backend Setup

Navigate to the backend directory:

    cd backend/BankingInsurance.Api

Restore packages:

    dotnet restore

Run the API:

    dotnet run

## Configuration

Configure database connection strings, SMTP settings,
authentication settings and other environment-specific
values locally.

Never commit passwords, encryption keys, certificates,
production connection strings or customer information.


## Key Technical Implementations

### 1. Secure Authentication
- Implemented secure user authentication using ASP.NET Core Web API.
- Email OTP-based authentication.
- Google Authenticator-based Two-Factor Authentication (2FA).
- Configurable authentication methods.
- Authentication and login-attempt handling.

### 2. Role-Based Access Control (RBAC)
- Role-based access to portal modules.
- User Management and access control.
- Protected application operations based on user authorization.

### 3. Customer Management
- Customer listing and search.
- Customer details management.
- Customer status management.
- Backend repository-based data access.

### 4. Business Dashboard
- Business KPI dashboard.
- Customer statistics.
- Active and inactive customer information.
- Dashboard data retrieved through backend APIs.

### 5. Policy Management and Document Processing
- Multiple policy document upload.
- Support for PDF, JPG, JPEG, PNG, TIFF, XLSX and XLSM formats.
- Policy document text extraction.
- Excel-based policy data extraction.
- PDF text extraction.
- OCR-based document processing using Tesseract.
- Policy field extraction and validation.
- Policy review and submission workflow.
- Import batch management.

### 6. Backend Engineering
- ASP.NET Core Web API using .NET 9.
- Controller, service and repository-based organization.
- SQL Server database integration.
- Redis integration.
- Configuration-driven application settings.
- AES-based configuration cryptography support.


## Developer Setup Guide

### Prerequisites

Install the following software before running the application:

| Software | Requirement |
|---|---|
| Visual Studio 2022 or VS Code | Development IDE |
| .NET SDK | .NET 9 |
| Node.js | Compatible with the Vite project |
| npm | Frontend package management |
| SQL Server | Database |
| SQL Server Management Studio | Database management |
| Redis | Required if enabled in application configuration |
| Git | Source code management |

Verify installations:

```powershell
dotnet --version
node --version
npm --version
git --version
```

### Step 1: Clone the Repository

```powershell
git clone https://github.com/Premnathshinde/Banking-Insurance-Portal.git

cd Banking-Insurance-Portal
```

### Step 2: Configure the Backend

Navigate to the backend directory:

```powershell
cd backend/BankingInsurance.Api
```

Restore NuGet packages:

```powershell
dotnet restore
```

Build the backend:

```powershell
dotnet build
```

### Step 3: Configure Application Settings

Create local configuration files from the sanitized examples, if they do not already exist:

```powershell
Copy-Item appsettings.example.json appsettings.json
```

Configure the following settings locally:

- SQL Server connection string.
- Redis connection settings.
- SMTP server and email credentials.
- Authentication and OTP settings.
- Other environment-specific application settings.

Keep actual credentials and secrets outside source control.

If your application requires development-specific settings, create and configure `appsettings.Development.json` locally.

### Step 4: Configure SQL Server

1. Install and start SQL Server.
2. Connect through SQL Server Management Studio.
3. Create or restore the required application database.
4. Configure the local database connection string.
5. Ensure the database login has the required permissions.

The database schema and required stored procedures must be available before running database-dependent features.

### Step 5: Configure Redis

1. Install and start Redis if the application configuration requires it.
2. Configure the local Redis connection.
3. Verify connectivity.
4. Ensure the configured Redis authentication settings match your local environment.

### Step 6: Run the Backend API

From the backend project directory:

```powershell
dotnet run
```

Check the terminal for the API listening URL.

### Step 7: Configure the React Frontend

Open another PowerShell terminal.

Navigate to:

```powershell
cd frontend/banking-insurance-ui
```

Install frontend dependencies:

```powershell
npm install
```

Check the API base URL configuration in:

- `vite.config.js`
- `src/api/apiClient.js`
- `src/services/api.js`

Configure the frontend to communicate with your locally running backend API.

### Step 8: Run the React Application

```powershell
npm run dev
```

Open the local Vite URL displayed in the terminal.

### Step 9: Verify Application Functionality

Verify the following modules:

- User Login
- Email OTP Authentication
- Google Authenticator 2FA
- Dashboard
- Customer Management
- Policy Management
- Policy Document Upload and Extraction
- User Management
- Role-Based Access Control

### Troubleshooting

**Backend build failure**

```powershell
dotnet restore
dotnet clean
dotnet build
```

**Frontend dependency issues**

```powershell
npm install
npm run dev
```

**Database connection failure**

Verify the SQL Server service, database name, connection string and database permissions.

**Redis connection failure**

Verify that Redis is running and the configured connection settings are correct.

**API communication failure**

Verify that the backend is running and that the frontend API URL and Vite proxy configuration point to the correct backend endpoint.


