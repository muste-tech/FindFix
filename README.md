# FindFix

FindFix is a web marketplace that connects customers with repair technicians. A customer searches for a service in their area, sends a job request, and leaves a review after the work is done. Technicians build a profile, accept or decline jobs, and track each job through to completion.

## Features

- Customer and technician registration and login
# FindFix

FindFix is a web marketplace that connects customers with repair technicians. A customer searches for a service in their area, sends a job request, and leaves a review after the work is done. Technicians build a profile, accept or decline jobs, and track each job through to completion.

## Features

**Customers**
- Register and log in
- Edit profile (location)
- Search for technicians by service and location, ordered by weighted rating
- View technician profiles with qualifications
- Send job requests to a technician
- Track requests on My Requests
- Leave a 1 to 5 star review on a completed job (one review per job)

**Technicians**
- Register and log in
- Complete a profile: services offered, location, experience, description, qualifications (with a certificate file), and a photo
- View incoming job requests
- Accept or decline pending jobs
- Start an accepted job, then mark it complete
- Browser notifications for job status changes while the site is open

**Account and security**
- ASP.NET Identity for accounts, passwords, and roles
- Email confirmation on signup: new accounts cannot log in until the emailed link is opened
- Forgot password by email link (ASP.NET Identity reset token), not security questions
- Reset links are single use, expire, and are only sent for confirmed accounts
- The reset form never reveals whether an account exists
- Anti-forgery tokens on all state-changing form submissions
- Account lockout after 3 wrong passwords, stored in the database, for 30 minutes

**Admin**
- Dashboard of technicians and customers with job and review counts
- Verify or unverify a technician (shown as a Verified badge to customers)
- Add states and areas, and hide or show them, without touching SQL

## Tech Stack

- ASP.NET Core MVC (.NET 10)
- Entity Framework Core with Pomelo/Microting MySQL provider
- MySQL 8
- ASP.NET Identity
- Razor views with Bootstrap
- Vanilla JavaScript for notifications

## Project Structure

```
FindFix/
├── Controllers/     Account, Customer, Technician, Admin, Notifications
├── Models/          Customer, Technician, JobRequest, Review, Service, SecurityQuestion
├── Services/        CustomerQuestionBuilder, TechnicianQuestionBuilder
├── Data/            AppDbContext
├── Views/           Razor pages per controller
└── wwwroot/js/      notifications.js
```

## Getting Started

### Prerequisites

- .NET 10 SDK
- MySQL 8 server running locally
-  VS Code with the C# extension

### Setup

1. Clone the repository:
   ```
   git clone https://github.com/muste-tech/FindFix.git
   cd FindFix
   ```

2. Create an empty MySQL database:
   ```sql
   CREATE DATABASE findfix_db;
   ```

3. Store your database connection string in user secrets, so the password never goes into source control:
   ```
   cd FindFix
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=findfix_db;User=root;Password=YOUR_PASSWORD;"
   ```

4. Apply the database migrations:
   ```
   dotnet ef database update
   ```

5. Run the app:
   ```
   dotnet run
   ```
   Open the URL printed by `dotnet run` (for example `https://localhost:7242`) in your browser.

### Email in Development

With `Email:Enabled` set to `false`, signup and password reset do not send mail: the links are logged and also shown on screen (confirmation on the log-in page, reset on the confirmation page). To send real mail, add the `Email:Host`, `Email:Port`, `Email:Username`, `Email:Password`, and `Email:From` secrets and set `Email:Enabled` to `true` in `appsettings.Development.json`.

### Demo Data

After setup, the database is empty. Sign up as a technician; the confirmation link appears on the log-in page in Development, so open it, then complete the technician profile. Sign up as a customer the same way, search for the technician, send a request, then accept, start, and complete the job as the technician. Log in as the customer to leave a review.

To enable job notifications, log in and click **Turn on job notifications**, then allow the browser prompt. Notifications work on `localhost`. On a live site they require HTTPS.

## Known Limitations

- **Email delivery is configured but disabled in Development.** `appsettings.Development.json` sets `Email:Enabled` to `false`, so the app logs the confirmation and reset links and shows them on screen instead of sending mail. Set `Email:Enabled` to `true` (and fill the `Email:*` secrets) to send real mail; the sender has a 10 second timeout so a blocked mail server cannot hang a page.
- **No SMS delivery yet.** Notifications only appear while the site is open in a browser. Closed-app push notifications need a push service, which is planned.
- **Customer location** is entered on the profile page, but customers are not asked for other details.
- **Not deployed.** The app runs locally. Production use needs HTTPS and a secure secret store.

## Planned Next Steps

- Push notifications when the site is closed
- A WhatsApp contact link, and later an AI assistant that suggests a service from a customer's description
- Map view of the technician's location once a job is in progress
- Seasonal maintenance reminders and a technician spotlight
- Upgrading MailKit, MimeKit, and System.Security.Cryptography.Pkcs past their published advisories

## Screenshots

Add screenshots to an `images/` folder and link them here, for example:

```markdown
![Search results](images/search.png)
![Technician requests](images/technician-requests.png)
![Leave a review](images/leave-review.png)
```