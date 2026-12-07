# FindFix

FindFix is a web marketplace that connects customers with repair technicians on and around the FUTA campus in Akure. A customer searches for a service in their area, sends a job request, and leaves a review after the work is done. Technicians build a profile, accept or decline jobs, and track each job through to completion.

The app is **FUTA-only**: there is a single location state (FUTA Campus) and every gate, hostel, faculty, landmark, worship centre, and surrounding lodge area is available as an area, so nobody has to type their own location. Service and area are both dropdowns.

## Features

**Customers**
- Register and log in
- Edit profile: full name, phone number, oval profile photo, and area around campus
- Search for technicians by service and area, ordered by weighted rating
- View technician profiles with qualifications, ratings, and an enlarged profile photo
- Send job requests to a technician
- Track requests on My Requests, with fault photos that open full size on click
- Leave a 1 to 5 star review on a completed job (one review per job)

**Technicians**
- Register and log in
- Complete a profile: services offered, area, experience, description, qualifications (with a certificate file), phone number, and photo
- View incoming job requests, including the customer's photo and any fault photo, both enlargeable on click
- Accept or decline pending jobs
- Start an accepted job, then mark it complete
- Toggle availability to hide from search while busy
- See their own reviews, average rating, and a 5-to-1 star breakdown

**Live updates**
- Job status changes (new request, accepted, declined, started, completed, cancelled) are pushed over SignalR
- The page updates immediately, and an optional browser notification appears when the customer or technician has turned notifications on

**Account and security**
- ASP.NET Identity for accounts, passwords, and roles
- Email confirmation on signup: new accounts cannot log in until the emailed link is opened
- Forgot password by email link (ASP.NET Identity reset token), not security questions
- Reset links are single use, expire, and are only sent for confirmed accounts
- The reset form never reveals whether an account exists
- Anti-forgery tokens on all state-changing form submissions
- Account lockout after 3 wrong passwords, stored in the database, for 30 minutes
- Uploads are checked by extension and size, and stored under random file names

**Admin**
- Dashboard of technicians and customers with job and review counts
- Verify or unverify a technician (shown as a Verified badge to customers)
- Add areas and hide or show them, without touching SQL

## Tech Stack

- ASP.NET Core MVC (.NET 10)
- Entity Framework Core with the Microting MySQL provider
- MySQL 8
- ASP.NET Identity
- SignalR for real-time job updates
- Razor views with Bootstrap
- Vanilla JavaScript for notifications and the photo viewer

## Project Structure

```
FindFix/
â”œâ”€â”€ Controllers/     Account, Customer, Technician, Admin, Notification
â”œâ”€â”€ Hubs/            NotificationHub (SignalR)
â”œâ”€â”€ Models/          Customer, Technician, JobRequest, Review, Service, Location, LocationArea
â”œâ”€â”€ Services/        AppEmailSender, ImageServer, NotificationService, LocationSeeder, ServiceCatalog, ServiceSeeder
â”œâ”€â”€ Data/            AppDbContext
â”œâ”€â”€ Views/           Razor pages per controller
â””â”€â”€ wwwroot/
    â”œâ”€â”€ css/         theme.css (ovals, avatars, photo viewer)
    â”œâ”€â”€ js/          notifications.js, photo-viewer.js
    â””â”€â”€ lib/         Bootstrap, jQuery, SignalR client
```

## Getting Started

### Prerequisites

- .NET 10 SDK
- MySQL 8 server running locally
- VS Code with the C# extension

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

On startup the app creates the roles, seeds the FUTA location list (one state `FUTA Campus` plus 147 campus and Akure areas) and the service catalogue (80 services in 8 categories). Both seeders are safe to run repeatedly and only add what is missing. Old spellings â€” the `Akure â€¦` gates and the pre-2021 `School of Sciences` â€” are folded into the current names and hidden, and the old hand-typed service names (`carpentry`, `Shoe Maker`) are merged into the catalogue. Any other states are hidden rather than deleted, so their data can be restored.

### Email in Development

With `Email:Enabled` set to `false`, signup and password reset do not send mail: the links are logged and also shown on screen (confirmation on the log-in page, reset on the confirmation page). To send real mail, add the `Email:Host`, `Email:Port`, `Email:Username`, `Email:Password`, and `Email:From` secrets and set `Email:Enabled` to `true` in `appsettings.Development.json`.

### Demo Data

After setup, the database is empty. Sign up as a technician; the confirmation link appears on the log-in page in Development, so open it, then complete the technician profile. Sign up as a customer the same way, search for the technician, send a request, then accept, start, and complete the job as the technician. Log in as the customer to leave a review.

To enable live updates and browser notifications, log in and click **Turn on job notifications**, then allow the browser prompt. Status changes arrive over SignalR while the site is open; notifications work on `localhost` and need HTTPS on a live site.

## Known Limitations

- **Email delivery is configured but disabled in Development.** `appsettings.Development.json` sets `Email:Enabled` to `false`, so the app logs the confirmation and reset links and shows them on screen instead of sending mail. Set `Email:Enabled` to `true` (and fill the `Email:*` secrets) to send real mail; the sender has a 10 second timeout so a blocked mail server cannot hang a page.
- **No closed-app push.** SignalR only reaches open tabs. Notifications for a closed browser need a web push service, which is planned.
- **Locations are free text.** A technician's stored area is still compared with "contains", so someone who saved an area that is no longer in the list can still be found by a nearby keyword. The pickers themselves are dropdowns.
- **Location is Akure-wide, not just campus.** The area list includes Akure city landmarks (Leo Junction, Alagbaka, Ijapo, Oke-Aro, Isikan, Ilesa Garage) alongside the campus buildings and the lodge belt, because students travel between them.
- **Not deployed.** The app runs locally. Production use needs HTTPS and a secure secret store.

## Planned Next Steps

- Web push notifications so alerts arrive when the site is closed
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
