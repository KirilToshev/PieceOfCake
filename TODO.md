# TODO

Work through the numbered sections in order.

**Decided:** PieceOfCake is a shared library with user accounts, not an app for one household. A new dish is private, and only becomes public after a review. So dishes keep their approval step.

**Planned:** a mobile app and a web app, both in .NET. They share all code except the pages, see section 3. Keep them in mind in every earlier step.

## 1. Host on Azure and try it out

Everything is infrastructure as code, in this repo: Terraform for Azure and the GitHub settings, GitHub Actions for the CI/CD pipelines. The plan, known difficulties and open choices are in [docs/azure.md](docs/azure.md).

- [x] Install the Azure CLI and Terraform, and sign in with `az login`
- [x] Agree on the open choices in the plan: database login, region, and approval before deploying
- [x] Add the Terraform files that must stay private to `.gitignore`
- [x] `ci.yml`: build and run all tests on every pull request. Needs nothing from Azure, so it can come first
- [x] Protect `main` on GitHub: changes only through pull requests with a green `Build and test`
- [x] `deploy.yml`: build both images and push them to GitHub Container Registry
- [x] Learn the Terraform basics: create one harmless Azure resource from our own computer, then delete it
- [x] Move the `main` ruleset into Terraform with the other GitHub settings, and require `Build images` and `Check Terraform` too
- [x] Build both images in `ci.yml` too, so a broken Dockerfile is found before merging to `main`
- [x] `infra/bootstrap`: state storage, budget alert, the identity GitHub signs in with, and the `production` environment. Run once by hand
- [x] `infra/main`: free database, Container Apps environment, Web API and migrator job
- [x] Add the Terraform checks that don't need Azure to `ci.yml`: formatting and `validate`
- [x] Run `terraform plan` on pull requests, with its own read-only identity
- [x] Create the database users for the migrator and the Web API: run `infra/main/database-users.sql` in SSMS
- [x] `deploy.yml`: apply Terraform, run the migrator, then update the Web API
- [x] Check that the API is open only to our own IP address, because it had no login yet. It is open to everyone since section 2
- [x] Try a few requests from `PieceOfCake.WebApi.http`: list dishes, create a menu, fill its calendar, delete it
- [x] Add a `/health` endpoint, and API documentation at `/swagger`
- [x] Let Azure call `/health`, with probes in `infra/main/web-api.tf`

## 2. User accounts and roles

What users and roles can do is in [docs/users.md](docs/users.md).

**Decided:** accounts live in our own database, with ASP.NET Core Identity. It supports both planned apps: cookies for the web app, tokens for the mobile app. A separate login service, such as Duende IdentityServer or Microsoft Entra External ID, is more than one API with our own apps needs. It can be added later.

**Decided:** emails go through [Mailjet](https://www.mailjet.com/pricing/). It is free up to 200 emails a day and 6,000 a month, needs no credit card, and [stores its data in the EU](https://documentation.mailjet.com/hc/en-us/articles/360042712274). The code sends over SMTP, the standard way, so the service can be replaced later. Compared on 2026-12-27: Azure's own email service [is being retired](https://learn.microsoft.com/en-us/azure/communication-services/acs-retirement-and-breaking-changes-guide) and new resources can't use it, Resend stores its data in the US, and MailerSend is only free up to 500 emails a month.

- [x] Accounts: the Identity tables (new migration), and endpoints to register and sign in. Nothing is locked yet. Store the keys that protect the logins in the database too, otherwise everyone may be signed out when the API goes to sleep
- [x] Require a signed-in user for every endpoint by default. Keep `/health` open, because Azure calls it without a login and would restart the API
- [x] Add the roles `admin` and `reviewer`, a policy for each action, an endpoint where administrators give and take away roles, and a SQL script for the first administrator: `infra/main/first-admin.sql`
- [x] Replace the role `reviewer` by the claims `canEdit` and `canReview`, which are given directly to a user. `admin` is the only role left, and has both claims (new migration)
- [x] Store the owner of a dish and of a menu (new migration). The seeded dishes have no owner. Only the owner or an administrator may change them
- [x] Say who eats from a menu: registered users, and names for people without an account (new table `MenuPerson`)
- [x] An endpoint for what the signed-in user eats on a given date: `GET /api/meals?date=2026-01-31`
- [x] Give menus an optional name (new migration), and group what someone eats by menu, with the owner, period and name of each
- [x] When something can't be deleted because it is in use, say how many dishes or menus use it
- [x] Test each endpoint without a login, with the wrong role, and with the right one: `LockedEndpointsTests` finds them in the app itself, so new ones are tested too
- [x] Let people delete their own account, with their password: `POST /api/account/delete`
- [x] Emails with a code to confirm an address and to choose a new password. A small test mail server in Docker catches all emails, so it needs no domain, Mailjet account or key yet
- [x] Get a domain to send from: `piece-of-cake.app`, bought at Cloudflare. The web app can use it later too
- [x] Set the domain up in Mailjet, with the DNS records in `infra/main/dns.tf`: one that proves the domain is ours, and SPF, DKIM and DMARC, so our emails don't end up as spam. Mailjet has checked them: the domain is validated, and SPF and DKIM are OK
- [x] Give the Web API the Mailjet key. It is in the Azure Key Vault `kv-pieceofcake`, which only we and the Web API can read, see [docs/azure.md](docs/azure.md#passwords)
- [x] Send a first real email from production. It arrived in the inbox at Gmail, without a Mailjet logo, and SPF, DKIM and DMARC say PASS
- [x] Make DMARC strict (`p=reject` in `infra/main/dns.tf`), so others refuse emails that only pretend to come from us
- [x] Limit how often someone can register, try a password or a code, ask for an email, and add people by email. The numbers are in [docs/users.md](docs/users.md)
- [x] Remove the IP restriction on Azure. `/swagger` stays open to everyone
- [x] Give the API its own address, `api.piece-of-cake.app`, with a free certificate from Azure. `piece-of-cake.app` itself is for the web app
- [ ] Stop bots with many internet addresses, for example with [Cloudflare Turnstile](https://www.cloudflare.com/products/turnstile/). They can still register many accounts and use up the 200 emails of the day. It needs a part in the web app and the mobile app, so do it with those
- [ ] Before real users come: decide whether to pay for the database. The free one is only awake for about 55 hours a month, and then pauses until the next month, see "Paused at the limit" in [docs/azure.md](docs/azure.md#expect)

## 3. Web app

The first of two apps in .NET that use the Web API. The mobile app comes later, see section 7.

**Decided:** a [Blazor Web App](https://learn.microsoft.com/en-us/aspnet/core/blazor/) for the browser, and a native mobile app for Android and iOS with [.NET MAUI](https://learn.microsoft.com/en-us/dotnet/maui/what-is-maui). Each has its own pages, because MAUI can't make a web app. They share everything that doesn't draw a page: the DTOs, the code that calls the API, and the logic behind the pages. So when building the web app, keep that logic out of the `.razor` files, in a library that knows nothing about Blazor.

- [x] Agree on how they share code
- [x] Move the DTOs to their own project, `PieceOfCake.Contracts`, so the apps don't have to include the business logic
- [x] Decide where the web app runs. **Decided:** its code runs in the browser (WebAssembly), so it uses the API in the same way as the mobile app. The Web API serves it, so there is one container and one deployment. Running it on the server would need a constant connection, which keeps the container awake
- [x] A shared library for both apps, `PieceOfCake.Client`: the code that calls the API, signing in, the logic behind the pages, and the texts in English and Bulgarian
- [x] The first version of the web app, `PieceOfCake.Web`: signing in and out, and the list of dishes
- [x] Give the web app its address, `piece-of-cake.app`, in `infra/main/addresses.tf`. `api.piece-of-cake.app` leads to the same container
- [x] Web app: register, confirm the email address, and choose a new password
- [x] Web app: a page for each dish, with its ingredients and how to prepare it
- [x] Web app: add and change dishes. The form suggests products while you type, and only adds a new one when you ask for it
- [x] Web app: delete dishes. The page asks first, and explains when a menu still uses the dish
- [x] Web app: products, meal types and measure units, on the branch `feature/products-and-meal-types`. Who may do what is in [docs/users.md](docs/users.md#roles-and-claims). Each step gets its own commit:
  - [x] The policies check the claim `canEdit` instead of the role `admin`
  - [x] Endpoints where administrators give and take away claims: `api/claims/{claim}/users`
  - [x] `canEdit` also allows changing and deleting dishes of others, but never opens a private menu
  - [x] `GET /api/account` also returns `canEdit`, so the app knows which buttons to show
  - [x] Someone signed in who may not open a page sees "You don't have access to this page" instead of the login form. A page needs `[Authorize(Policy = Policies.CanEdit)]` for that
  - [x] One delete question for all pages: `DeleteViewModel` and `DeleteButton.razor`
  - [x] `/products`, for everyone signed in: one box to search and to add a product, so people see what is already there first. "Change" and "Delete" need `canEdit`. "Change" turns the row into a text field and says that the new name shows up in all dishes. A name that is taken shows the error next to the field. Products, measure units and meal types each have their own page and view model, because they will get different data. They only share the row
  - [x] `/meal-types` and `/measure-units`, with the same two parts, only with `canEdit`. Links in the header, also on a phone
  - [x] Check it in Chrome: both languages, phone width, only the keyboard, and the production Docker image
  - [x] When it is released: administrators have to sign in again, or wait up to an hour, before they can edit
- [x] Give meal types an order (new migration), with buttons to move them up and down. The API returns them in this order everywhere, and menus are planned in it. Before, dinner could be planned before lunch
- [x] Private and public dishes. Do it before the pages for menus, because those show dishes too. Each step gets its own commit
  - The rules are in [docs/users.md](docs/users.md#dishes), agreed on 2026-12-29. In short: a new dish is private, everyone sees the public ones, and until there is a review (section 4) only the starting dishes are public
  - [x] Write the rules in [docs/users.md](docs/users.md)
  - [x] The enumeration `DishVisibility`, with `Private` and `Public`, stored with each dish as text (new migration). It says who can see a dish, and `DishState` still says where it is in the review. Existing dishes without an owner become public, or only administrators would see them. The others become private, because nobody has reviewed them. Menus that already contain them keep them
  - [x] The API follows these rules: `GET /api/dishes` returns your own dishes, and `GET /api/dishes/page` also finds public ones, page by page. Changing or deleting a private dish of someone else gives a 404, and so does opening it. People who own a menu with that dish or eat from it can open it, and get a 403 when they try to change it. `canEdit` only counts for public dishes
  - [x] Let administrators include private dishes of others in a search, but only when they ask for it, with `includePrivate=true`. Without that, they get the same results as everyone else. The rule for it is its own `Specification`, and only administrators may use it. Others get a 403
  - [x] Plan menus from the right dishes: `Menu.GenerateCalendar` takes the public ones and the private ones of the menu's owner. Calendars that are already there don't change
  - [x] Deleting an account removes the private dishes and keeps the public ones, except that dishes in menus of others always stay
  - [x] Web app: one list with your private dishes and one with the public ones, and a search in both. Someone new has no private dishes yet and starts on this page, so it then suggests to add the first one. Administrators get a checkbox that also searches the private dishes of others
- [x] Endless lists for dishes, products and measure units, because a shared library gets long
  - [x] The API returns a page and a token for the next one, and searches in the database. The token says after which item to continue, so new items don't shift the pages, and the mobile app can use it too
  - [x] `PagedList` in `PieceOfCake.Client` loads page by page, for both apps. Meal types still load at once, because people choose their order
  - [x] The last list on a page loads more when people scroll near its end. The button stays for the keyboard, and for trying again after an error
  - [x] Show the dishes in rows, so more of them fit on the screen. `/reviews` keeps its cards
- [x] Show Bulgarian when the browser asks for `bg`, and not only for `bg-BG`. Which of the two a browser sends depends on its settings
- [x] Web app: choose English or Bulgarian with the flags next to your name. The choice is saved in the settings of the account (new migration)
- [x] Web app: the list of menus, and a page for each menu
  - `/menus` shows the menus from `GET /api/menus`, the newest period first: the name, or the period when it has none, the number of people and the meal types. It also says when the menu belongs to someone else
  - `/menus/{id}` shows the calendar: a card for each day, with its meals, and who eats which dish. The dishes are links. On a phone the days are below each other. The calendar starts with today, and the days before it are behind "Earlier days"
  - A menu without a calendar says so. Its owner gets a button to fill it, `POST /api/menus/{id}/calendar`
  - The owner can delete the menu, with the same question as for a dish. Others can leave it, `DELETE /api/menus/{id}/people/{place}`
  - The logic goes in `MenuListViewModel` and `MenuViewModel`
  - `GET /api/menus` returns to an administrator only their own menus and the ones they eat from, like for everyone else. They can still open other menus by their address
- [x] Web app: a form to add and change a menu: the name, the period, the number of people and the meal types. It says when a change empties the calendar. The owner chooses who eats on the page of the menu, because that never empties it
- [x] Web app: what you eat today as the first page, from `GET /api/meals`. The app sends the date. For each menu there is a card with your own dishes. Without any, the page suggests to add or fill a menu
- [x] Web app: change the password, delete the account, and a page where administrators give claims and the role `admin`
  - [x] `/account`, behind the email address at the top: change the password, and delete the account in two steps, with the password
  - [x] `/users`, only for administrators: the users with their claims, those who may do more than others first, and a search by email address. A click on a claim saves it at once. `GET /api/users` returns at most 50 users
  - [x] Give and take away the role `admin` on `/users` too. The page asks first, and has no button for your own role
  - [x] The claim `canManageAdmin`: only administrators with this claim can take the role `admin` away, and give and take away the claim itself. Every administrator can give the role. The first one gets it from `infra/main/first-admin.sql`
  - [x] When it is released: run `infra/main/first-admin.sql` again in SSMS, with the address of the first administrator, and sign in again. Until then nobody can take away the role
- [x] Give accounts a display name (new migration), which others see in menus instead of the email address. People choose it when they register or on `/account`. It is optional, because older accounts have none: others then still see the address
- [x] Invite someone to a menu with a link, also when they have no account yet (new migration). The rules are in [docs/users.md](docs/users.md#menus), agreed on 2026-12-30
- [x] Turn a name in a menu into a user, for when they get an account. They keep their place and dishes. The invite link does this: whoever uses it takes the place
- [x] Private and public products, agreed on 2026-12-31. The rules are in [docs/users.md](docs/users.md#products)
  - [x] The owner and the visibility of a product (new migration). Existing products become public. Dishes and products share the enumeration `Visibility`
  - [x] Who can see and change a product: `ICurrentUser.CanSee` and `CanChange`. The policy `ManageProducts` is gone, because it also depends on the owner
  - [x] A new product in a dish is stored together with the dish: `productName` instead of `productId`. A dish refuses private products of others
  - [x] A public product replaces the private ones with the same name, in `Product`
  - [x] `Dish.ApproveAsync` makes all products of the dish public, see section 4
  - [x] Web app: `/products` has the sections "Private" and "Public". Editors, reviewers and administrators also see whose private product it is
- [x] Up to 5 pictures for a dish, agreed on 2026-12-31. The rules are in [docs/users.md](docs/users.md#pictures)
  - [x] Pictures are in the database (new migration): `DishPictures`, and `DishPictureContents` for the files, so loading a dish never loads them
  - [x] `POST /api/pictures` uploads one, and saving a dish with `pictureIds` puts it there. So all changes of a dish are saved together, with one decision about the review
  - [x] `GET /api/pictures/{id}` and `/small`, for everyone who can open the dish. Browsers keep them for a year, because a picture never changes
  - [x] `PictureShrinker` checks the file, draws it again in two sizes and leaves out where it was taken. The library is SkiaSharp
  - [x] Only another recipe or a new picture needs a new review. Before, every change did
  - [x] Web app: choose, order and remove pictures in the form, all of them on the page of the dish, and the first one in `/dishes` and `/reviews`
  - [x] Check it in Chrome, with the keyboard and in both languages, and on a phone: an iPhone has to turn its own photos (HEIC) into JPEG
  - [ ] Move the pictures to Azure Blob Storage when they take about 10 GB

## 4. Dish approval

The owner of a private dish asks to make it public, and someone with `canReview` decides.

The rules are in [docs/users.md](docs/users.md#dishes), the last ones agreed on 2026-12-31.

- [x] Endpoints to ask for a public dish and take that back, `POST` and `DELETE /api/dishes/{id}/approval-request`, and for people with `canReview` the list `GET /api/dishes/awaiting-approval`, `POST /api/dishes/{id}/approve` and `POST /api/dishes/{id}/reject`. Rejecting needs a reason
- [x] Store who approved or rejected a dish, when, and why it was rejected (new migration). It also makes public dishes `Active` again that became a draft after a change
- [x] People with `canReview` can open a private dish while it waits for approval, and only then
- [x] Another recipe or a new picture by the owner makes a public dish private, and ends the request or the review. A change by someone with `canEdit` or an administrator doesn't
- [x] A reviewer can't approve a recipe that changed after they opened it, also not at the same moment
- [x] Web app: the owner asks on the page of the dish and sees the answer there. `/reviews` lists the dishes that wait, for people with `canReview`. The form says what a change does to the approval
- [x] Translate the names of the states in the error about a wrong transition
- [x] Check it in Chrome: both languages, phone width and only the keyboard
- [ ] Later: a reviewer can send a public dish to the editors, for a small mistake that needs no rejection. That is a new state next to `Active`, something like `AwaitingEditorReview`. Agree first on whether the dish stays public meanwhile, and who ends it. Until then a reviewer can only reject it, which makes it private

## 5. Menus people can follow

The point of the app is that nobody has to decide every day what to eat. The calendar is filled now, but people still have to correct the plan in their head. What is missing, the rules and the open questions are in [docs/menus.md](docs/menus.md), agreed on 2027-01-01.

**Decided:** this comes before friends, because it is the main idea of the app.

- [ ] **This is the next step.** Shuffle and choose: the app proposes random dishes, people select the ones they like, and shuffle the others again until the menu is right. The rules are in [docs/menus.md](docs/menus.md#first-improvement-shuffle-and-choose)
- [ ] Keep a meal together: everyone eats the same dish when possible. Then also change the rule about places in [docs/users.md](docs/users.md#menus)
- [ ] One algorithm with rules that can be switched on together, instead of a strategy for each `MenuType`. The first rule is variety: avoid what people ate in the last weeks
- [ ] Rules for favourites, and for using up ingredients
- [ ] Cooking time: on a dish, and how much of it a menu may take
- [ ] Measure units that the app can convert to grams, also for "1 pcs" of a product
- [ ] A shopping list for a menu: the products of all its dishes, added up. `MenuSummary` in Core is an empty start for this
- [ ] Calories, protein, carbohydrates and fat of products, and menus that fit the calories of each user. People get different portions of the same dish
- [ ] Budget: prices of products, and how much a menu may cost
- To decide: whether friends, section 6, wait for all of these steps or only for the first ones
- Only an idea, not to be built: allergies, diets and disliked food for each person

## 6. Friends

Users link to one another, and the owner of a menu can then only add their friends to it. The rules are in [docs/users.md](docs/users.md#friends).

**Decided:** this is a large feature, so it comes after the first version of the web app, and after section 5. Until then the owner of a menu adds people as they can now: by name, or by email address when they have an account.

- [ ] Friend requests: ask someone by their exact email address (new table)
- [ ] Accept or refuse a request, and stop being friends. Agree first on which states a request can have, and whether someone can ask again after a refusal
- [ ] A list of your friends with their user ids, which a new menu needs, and of the requests that wait for an answer
- [ ] Only let the owner of a menu add friends to it, or people by name. Also when they create it. Everyone who is already in a menu keeps their place
- [ ] Save family members without an account next to your friends, to pick them for a menu instead of typing their names again
- [ ] Pages for all of this in the web app

## 7. Mobile app

One app for Android and iOS, with .NET MAUI and `PieceOfCake.Client`. Why, and what it shares with the web app, is in section 3.

**Decided:** it comes after everything above. Then its pages can follow the finished ones of the web app.

Android can be built and tried on our own computer. iOS needs a Mac to build it, and a paid Apple developer account to give it to others.

- [ ] A new project, `PieceOfCake.Mobile`, that starts on an Android emulator and calls the API
- [ ] Sign in: an `ILoginMethod` that keeps the token safely on the phone, and renews it with `POST /api/account/refresh`
- [ ] The language: an `ILanguageSwitcher`. It uses the language of the account, or else the one of the phone
- [ ] What you eat today, as the first page
- [ ] Menus and dishes: first only to read them, then to add and change them. The app has to shrink photos and turn them the right way up before it uploads them
- [ ] Register, confirm the email address, choose a new password, and the page of your account
- [ ] The pages for dish approval and friends
- [ ] Try it on an iPhone. Agree first on which Mac builds it
- [ ] Build both versions in CI
- To decide: how people get the app, for example from Google Play and the App Store. Both ask for a developer account

## Later

- [ ] Keep the approved version of a dish for others while an edited one waits for approval
- [ ] Let an administrator replace a product by another one in all dishes, and then delete it. For duplicates
- [ ] Clean up unused dishes. A background worker looks for dishes that are private, have no owner and are not in any menu, and marks them for deletion. People with `canEdit` and administrators see the marked ones on their own page, "Unused dishes", and can delete them there. The worker never deletes anything itself
  - Such a dish is left over when someone deletes their account while a menu of someone else contains it, and that menu is deleted later
  - To decide: how the worker runs. The Web API sleeps when nobody uses it, so a worker inside it would not run on time. A Container Apps job with a schedule can, but each run keeps the free database awake for at least 15 minutes, of about 55 hours a month. So run it rarely, for example once a week
  - Private products without an owner are left over in the same way. Editors can already see and delete those on `/products`
  - `canEdit` doesn't count for private dishes now, so this page needs an exception. Add it to [docs/users.md](docs/users.md#dishes) first
- [ ] When there are about a thousand dishes: measure how long the list of public dishes takes. If it is slow, add an index on `(Visibility, Name)` to the dishes, and a simple condition on the name to `NamedRepository`, so the database can start at the right place
- [ ] Cache the lookups in `DishService`
- [ ] Encrypt the keys that protect the logins, for example with Azure Key Vault. Now anyone who can read our database could use them to sign in as someone else

## Done

- [x] EF Core mappings, repositories and `IUnitOfWork`, with the Specification pattern
- [x] DAL tests against SQL Server in Docker
- [x] First migration, starting data, and `PieceOfCake.DbMigrator` to apply them
- [x] Application services, and controllers for all features, with tests over HTTP
- [x] Menus are limited to 31 days and 20 people, and refuse unknown meal types
