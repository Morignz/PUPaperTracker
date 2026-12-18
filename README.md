# PUPaperTracker

**PUP Capstone Repository & Topic Uniqueness Platform**

A C# ASP.NET Core MVC web application designed to help PUP students check the uniqueness of their proposed research topics, prevent duplicate research proposals, and access a centralized repository of approved capstone projects.

## About the Project

PUPaperTracker is a web-based platform developed for the Polytechnic University of the Philippines (PUP). It allows students to check their research titles, abstracts, and manuscripts against existing projects to identify similarities and potential duplicates.

## Features

- User Authentication (Login and Sign Up)
- OTP Email Verification
- Account Lockout Protection
- Password Management
- Role-Based Dashboards (Student, Faculty, Admin)
- Research Title Checking
- Proposal Submission and Review
- Similarity Checking (Title, Abstract, and Manuscript)
- Similarity Results and Flagging
- Proposal Approval and Revision
- Capstone Research Repository
- Search and Filter Functionality
- User and Archive Management
- Guest Access

## Tech Stack

- **Language:** C#
- **Framework:** ASP.NET Core MVC
- **Frontend:** HTML, CSS, JavaScript, Bootstrap, Razor Views
- **Backend:** ASP.NET Core
- **Database:** Microsoft SQL Server
- **ORM:** Entity Framework Core
- **Version Control:** Git and GitHub

## Project Structure

```text
PUPaperTracker/
├── Controllers/
├── Data/
├── Design/
├── Helpers/
├── Migrations/
├── Models/
├── Properties/
├── Services/
├── ViewComponents/
├── Views/
├── design-assets/
├── wwwroot/
├── .gitattributes
├── .gitignore
├── PUPaperTracker.csproj
├── PUPaperTracker.slnx
├── Program.cs
├── README.md
├── appsettings.Development.json
└── appsettings.json

```
## Installation

### 1. Clone the Repository

```bash
git clone https://github.com/Morignz/PUPaperTracker.git
```

### 2. Navigate to the Project Folder

```bash
cd PUPaperTracker
```

### 3. Restore the Required Packages

```bash
dotnet restore
```

## Getting Started

Run the Application

```bash
dotnet run
```

