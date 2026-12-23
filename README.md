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
