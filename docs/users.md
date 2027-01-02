# Users and roles

What people can do in PieceOfCake, seen from the business side. Agreed on 2026-12-26, and expected to grow while we build it. Add new questions here until they are answered. The steps are in [TODO.md](../TODO.md).

## Requirements

### Accounts

- People register with an email address and a password. They can only sign in after **confirming the address**: we email a code of 6 digits, and they type it in the app.
- Whoever forgot their password gets a code in the same way, and chooses a new password with it. Their other devices then have to sign in again, within an hour.
- Whoever knows their password changes it on the page `/account`. They stay signed in there, and their other devices have to sign in again too.
- A code works for 15 minutes and for 5 tries. After that, or when the email never came, people ask for a new one. Only the newest code works.
- We send codes and not links, because they work the same in both apps, and don't need a web page.
- When someone registers with the address of someone else, they can't use the account. The real owner can take it over with "forgot password".
- People can choose a **display name** of up to 50 characters, when they register or later on the page `/account`. Others see it in the menus they share, instead of the email address. It is optional: without one, others see the address. Two people can have the same name. It can't contain an @, so nobody can pretend to have the address of someone else.
- The web app is in English or Bulgarian. At first the browser decides which one. Someone who is signed in can **choose the language** with the flags next to their name. It is saved with their account, so they get it on every device.
- Emails are in English or Bulgarian, like the app of the person who asked for it.

Nobody can do these things too often. Whoever does gets an error 429, which also says how long to wait:

| What | Limit | Counted per |
|---|---|---|
| Trying a password or a code | 20 in 5 minutes | Internet address |
| Registering, or asking for a code | 10 in an hour | Internet address |
| Asking for a code | 5 in an hour | Person who gets the code |
| Adding someone to a menu | 30 in an hour | User who adds them |
| Uploading a picture | 60 in an hour | User who uploads it |

A family or an office often shares one internet address, so these limits are higher than one person needs.
- Accounts from before 2026-12-27 count as confirmed, because only we could register then.

### Dishes

- A dish has an **owner**: the user who added it. The starting dishes have no owner, so changing them needs `canEdit`.
- A dish is **private** or **public**. A new one is private.
- Only the owner and administrators can see, change and delete a **private** dish. For everyone else it looks like it doesn't exist. There are two exceptions, who can only read it: people who own a menu with that dish or eat from it, and people with `canReview` while it waits for a review.
- Everyone can see a **public** dish. The owner and people with `canEdit` can change and delete it.
- The page with dishes has two lists: your own **private** ones, and all **public** ones, where your own are marked. A search looks through both. This is the same for administrators, so their own dishes don't get lost. They open a private dish of someone else by its address, or ask the search explicitly to include private dishes.
- A menu is planned from the public dishes and the private ones of its owner. Everyone who eats from the menu can open the recipe of such a private dish. So can the owner of an older menu, which can still contain private dishes of others. They can't change it, and don't find it in their own list or search.
- The owner can ask to make a dish public, and so can an administrator. Then someone with `canReview` **approves** or **rejects** it, also when it is their own. It stays private while it waits, and also after a rejection. Whoever can ask can also take the request back.
- Reviewers get a list of all dishes that wait, the oldest request first. They see whose dish it is, like with private products, and which new products become public with it.
- A reviewer can only decide about the recipe they have read. When the owner changes the dish and asks again in the meantime, the reviewer has to open it again.
- An approved dish also stores **who approved it and when**.
- A rejected dish stores **who rejected it, when and why**. The reason is required, and the owner can see it.
- The owner sees when it was approved or rejected, but **not by whom**, because that can be the email address of someone without a display name. Reviewers and administrators see the name. People who only have the dish in a menu see nothing of the review.
- A reviewer can also **take back an approval**, with a reason. The dish is then rejected and private again. Its products stay public. This doesn't work for a public dish without an owner, because nobody would improve it.
- When the owner changes the **recipe** of a public dish, or of one that waits, or **adds a picture**, it becomes a private draft. Who approved it and when is cleared, and the owner has to **ask again**. The form says so before they save. Saving without a change, putting the ingredients in another order, and removing or reordering pictures don't need a new review.
- When someone with `canEdit` changes a public dish, it stays public, because we trust them. That also counts for their own public dishes. A dish of their own that isn't public yet needs a review like any other.
- When an administrator changes a dish, it stays public or keeps waiting.
- Saving a rejected dish clears the rejection. The owner has to do that before they can ask again. Removing a bad picture is enough.
- There is no button to make a public dish private again. Agreed on 2026-12-31, and it can still come later.
- Menus that already contain a dish keep it after a change, also when it became private, and show the new recipe. Keeping the old version for others until the new one is approved comes later.

#### Pictures

Agreed on 2026-12-31.

- A dish can have up to **5 pictures**. They are optional, also for a public dish.
- The first one is for the lists. Whoever can change the dish can also change the order.
- **Whoever can open the dish can see its pictures**, and nobody else. A picture that isn't in a dish yet can only be seen by the user who uploaded it.
- People can choose a JPEG, PNG or WebP of up to 15 MB. The app shrinks it to 1600 pixels before it uploads it, and the server makes a small version of 400 pixels for the lists. It stores both as JPEG, without the other details in the file, such as the place where the photo was taken.
- One user can upload **200 MB in total**, about 75 dishes with 5 pictures or more, because the free database is full at 32 GB and then nobody can save anything. Pictures count for whoever uploaded them, also in a dish of someone else. Removing pictures or deleting dishes makes room again.
- A picture that is uploaded but not saved with a dish is deleted after a day, when someone uploads the next one.
- The form asks people to only upload pictures that they took or may share.

### Products

Agreed on 2026-12-31.

- A product has an **owner**, the user who added it, and is **private** or **public**, like a dish. The starting products and all products from before 2026-12-31 are public, and have no owner.
- A **private** product is seen by its owner, and by everyone who looks after the library: administrators and people with `canEdit` or `canReview`. They also see whose it is: the display name, or the email address of someone without one. For everyone else it looks like it doesn't exist. But everyone who can open a dish sees all its products.
- The owner, people with `canEdit` and administrators can change and delete a private product. This is different from dishes, where `canEdit` doesn't count for private ones.
- Only people with `canEdit` and administrators can change and delete a **public** product, not its owner, because a new name shows up in the dishes of others. It never becomes private again.
- Someone who types an unknown product in a dish can add it. It is stored together with the dish, as a private product of the dish's owner. So nothing is left behind when they don't save the dish.
- On the page with all products, most people add a private one. People with `canEdit` and administrators add a public one there.
- A dish can only contain public products and the private ones of **its owner**, also when an administrator changes the dish. The form only suggests those, so editors don't find private products of others there.
- When a dish becomes public, **all its products become public** too. When someone changes a public dish and it stays public, its new products become public at once.
- Two people can have a private product with the same name, because they don't see each other's. A name is only taken when there is a public product with it, or a private one of the same owner.
- A public product **replaces all private ones with its name**: when it is added, when it gets a new name, and when it becomes public with a dish. The dishes of everyone then use the public one, and the private ones are deleted. A new name is refused when a dish contains both products, because it would then have the same one twice.

### Menus

- A menu has an **owner**: the user who created it.
- Only its owner and an administrator choose the dishes. The others see them after the owner saves, and not every attempt. The rules are in [menus.md](menus.md#shuffle-and-choose).
- A menu can have a **name** of up to 50 characters, to tell menus apart. It is optional, and two menus can have the same one. A new name keeps the calendar. A change of the period, the number of people or the meal types empties it.
- A new menu gets a list of the **people who eat from it**. Each of them is a registered **user**, or only a **name** for someone without an account, such as a child. The number of people is the length of that list, unless the owner asks for more places.
- Meal types have an **order**, from the first meal of the day to the last. Someone with `canEdit` decides it for everyone, and a new one comes last. The apps show meals in this order, and a menu is planned in it, so what is left of lunch is for dinner. Moving a meal type later doesn't change the dishes in a calendar that is already there.
- User ids that aren't registered are refused, with a message that names them. Your own id is in `GET /api/account`. The ids of others are in the menus you share with them, and later in your list of friends.
- The owner only eats from the menu when they are in the list, so they can also plan for others. They stay the owner either way.
- Everyone has a **fixed place** in the menu: person 1, person 2 and so on. The calendar plans a dish for each person, and two people can get different dishes at the same meal, for example when leftovers run out.
- The app chooses the places: everyone gets the first free one. They keep it when someone else leaves. Only when the number of people is lowered can someone move to another place, and then the calendar is emptied anyway.
- Places can be **empty**: in a new menu, after removing someone, or after raising the number of people. Removing someone doesn't change the number of people or the calendar.
- Later, the owner can add one person at a time to an empty place: a user by their **exact email address**, so nobody can browse the users, or someone else by name.
- The owner can also **invite** someone with a link, for a free place or for the place of a name. We don't send it: the owner copies it and sends it themselves.
  - A link is for one place, and works **once**, for **7 days**. The owner sees it only right after making it. A new link for the same place replaces the old one, and the owner can cancel it.
  - Whoever opens the link has to sign in, or create an account first. Until then they only read that they are invited, not to what or by whom. We also can't tell them yet when the link no longer works, because the API only answers people who are signed in.
  - After signing in they see the menu's name and period, its owner, and whose place they take. They only join after a click on a button, because some chat apps open links by themselves.
  - Joining the place of a name replaces that name. The dishes of the place stay the same. This is how "Maria" becomes a user when she gets an account. We never match names by ourselves, because a stranger can have the same name.
  - Someone who is already in the menu can't use the link, so the owner can open it to look.
  - A place with an invitation is still free. But others who are added get a place without one first. If they get this place after all, the link stops working. It also stops when the owner removes the name, or lowers the number of people so far that the place is gone.
- The number of people can't be lower than the number of people with a place. The message says how many have to be removed first.
- A user, and also a name, can only be in a menu once. Two people called Maria need different names, such as "Maria B."
- Someone with only a name can't sign in, so they don't see the menu. The others see their dishes in the calendar.
- Menus are private. Only the owner, the users in it and an administrator can see one. They all see who is in it: users with their display name, or their email address when they have none, and others with their name. The calendar shows only the **numbers of their places**, such as "1, 2", because a name can be as long as an email address. The list of people above it says who has which number. Where the owner changes who eats, two people with the same name get their places too, such as "Maria (2)".
- The list of menus shows your own ones and the ones you eat from, also for administrators. They open a menu of someone else by its address.
- Users can't change a menu of someone else, but they can always remove themselves from it.
- A user can ask **what they eat on a given date**, in all menus they are in: `GET /api/meals?date=2026-01-31`. They only get their own dishes, not those of the other people. This also counts for administrators. Menus without a calendar have no meals yet. The first page of the web app shows this for today.
- These dishes are grouped by menu. Each menu comes with its owner, period and name, so people know which one it is. The owner is shown with their display name too, or their email address when they have none.
- The app has to send the date, also for today. The server doesn't know the time zone of the user, and for them it can already be tomorrow.

### Friends

Not in the first version. It comes after the first version of the web app, see section 6 of [TODO.md](../TODO.md). Until then, the owner of a menu can add anyone by name, and everyone who has an account.

- Users can link to one another, as **friends**. The other person has to accept first.
- You find a friend by their **exact email address**, so nobody can browse the users.
- The owner of a menu can only add friends to it, or people by name. Also when they create it.
- People can save **family members** without an account next to their friends, so they don't have to type the names for every menu.
- When two people stop being friends, they keep their places in each other's menus. The owner can still remove someone, and everyone can leave.

### Roles and claims

What someone may do besides their own things comes from **claims**. Administrators give them to a user, one by one, on the page `/users`:

- **`canEdit`**: change and delete what everyone shares, and add measure units and meal types. Private dishes and menus of others are not shared, so it doesn't count there. It does count for private products, because those become public with a dish.
- **`canReview`**: approve and reject dishes, and see private products.

There is one role, **`admin`**. It has both claims, and may also manage users. An administrator may do anything, also with what others added, except take the role away from others.

That needs one more claim, **`canManageAdmin`**, next to the role. It is not part of the role, so not every administrator has it. Someone with this claim can:

- take the role `admin` away from others. Then `canManageAdmin` goes too
- give `canManageAdmin` to other administrators, and take it away.

They can't take away their own role or their own `canManageAdmin`. So there is always at least one administrator left who can manage the others.

| | Everyone signed in | `canEdit` | `canReview` | `admin` |
|---|---|---|---|---|
| Add dishes, change and delete their own | Yes | Yes | Yes | Yes |
| See private products of others | No | Yes | Yes | Yes |
| Ask to make a dish public | Their own | Their own | Their own | Yes |
| See all dishes that wait for approval | No | No | Yes | Yes |
| Approve and reject dishes, also their own, and take back an approval | No | No | Yes | Yes |
| Change and delete public dishes of others | No | Yes | No | Yes |
| See, change and delete private dishes of others | No | No | No | Yes |
| Add products, change and delete their own private ones | Yes | Yes | Yes | Yes |
| Change and delete public products, and private ones of others | No | Yes | No | Yes |
| Add, change and delete measure units and meal types, and put meal types in order | No | Yes | No | Yes |
| See, change and delete menus of others | No | No | No | Yes |
| See and search all users, by email address | No | No | No | Yes |
| Give and take away `canEdit` and `canReview` | No | No | No | Yes |
| Give the role `admin` | No | No | No | Yes |
| Take away the role `admin`, and give and take away `canManageAdmin` | No | No | No | Only with `canManageAdmin` |

The first administrator registers normally. Then we give them the role and `canManageAdmin` with a SQL script, `infra/main/first-admin.sql`, run once by hand.

After that, administrators choose the others on the page `/users`. It asks before it gives or takes away the role, because an administrator may see and change almost everything. It also warns administrators who can't take the role away again. Someone who loses the role keeps `canEdit` and `canReview` when these were given to them directly. Administrators without `canManageAdmin` see who has that claim, but can't change it.

Measure units and meal types are short lists that rarely change, and duplicates would spoil the shopping list later. That is why adding them needs `canEdit`.

Nobody can delete something that is still in use, not even an administrator, because that would break the dishes and menus of others. The message says how many use it, for example "Product can't be deleted, because it is used in 5 dishes". It also counts the private menus of others, but doesn't say whose they are.

### Deleting an account

People can delete their own account on the page `/account`, which the app stores require too. They have to type their password, because it can't be undone. Private things go, and shared things stay:

- Their menus are deleted, also for the people linked to them.
- Their public dishes stay without an owner, and so do the private ones that menus of others contain. Changing the public ones needs `canEdit`, and only an administrator can change the private ones. Their other dishes are deleted. When a private dish that stays was waiting for approval, the request ends.
- The pictures stay with the dishes that stay. Their other pictures are deleted.
- The same goes for their products: the public ones stay without an owner, and so do the private ones in dishes that stay. Their other products are deleted.
- Their places in menus of others become empty.
- Where they approved or rejected a dish, the date stays and the user is removed.

Administrators can't delete their account, for the same reason that they can't take away their own role. Someone with `canManageAdmin` has to take it away first.

A phone that is still signed in can use the app for up to an hour, because its token doesn't ask the database. It finds no menus, because they are deleted. Adding a dish or a menu fails with an error 500, because the database refuses an owner without an account. After that hour it can't get a new token.

## How we build it

- Accounts are kept in our own database with ASP.NET Core Identity. The web app signs in with a cookie and the mobile app with a token.
- The pages and files of the web app are open to everyone, because they contain no data. The app asks people to sign in, and the API checks every request.
- What people choose for themselves is in columns of the table `AspNetUsers` that start with `Settings_`. The web app also keeps the language in a cookie, because the pages must open without the database. The cookie stays after signing out, and changes when someone else signs in.
- Dishes and menus only store the id of a user. Core knows nothing about passwords or how people sign in, so the login can be replaced later.
- The table `MenuPerson` stores who has which place in a menu, with either the id of a user or a name. Empty places are not stored.
- The table `MenuInvitation` stores the open invitations of a menu, at most one for each place. It only has a hash of the code in the link, so nobody can use what is in the database. An invitation is deleted when someone uses or cancels it. An expired one stays until the place gets a new one or someone else, but no longer works.
- Which user eats which dish follows from the menu: its calendar and the user's place. Dishes don't store it, because a dish is a recipe that many menus can use, and the calendar can be generated again.
- Whether someone may change a dish or a menu depends on its owner, so the services in Application check that. For someone else, a menu or a private dish looks like it doesn't exist.
- Each action has its own policy, which says which claim or role it needs. Controllers only name the policy.
- The policies look at the claims, and never add "or an administrator". The role `admin` carries `canEdit` and `canReview` itself, in the table `AspNetRoleClaims`. The claims of a user are in `AspNetUserClaims`.
- ASP.NET Core Identity checks the codes, but `EmailCodeProvider` makes them. The codes that come with Identity can be guessed without a limit. Only a hash of a code is stored, in the table `AspNetUserTokens`.
- The limits are in the folder `RateLimiting` of the Web API. An endpoint that everyone can use needs one, and a test fails when it is missing. The counts are in memory, which only works while one copy of the app is running (`max_replicas = 1`).
- Emails go out over SMTP, with the settings in the `Email` section. On our own computer, a test mail server in Docker catches them.
- The claims and the role are part of the cookie and the token. A change counts after signing in again, or within an hour otherwise.
