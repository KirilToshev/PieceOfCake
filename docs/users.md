# Users and roles

What people can do in PieceOfCake, seen from the business side. Agreed on 2026-12-26, and expected to grow while we build it. Add new questions here until they are answered. The steps are in [TODO.md](../TODO.md).

## Requirements

### Dishes

- A dish has an **owner**: the user who added it. The starting dishes have no owner, so only an administrator can change them.
- An approved dish also stores **who approved it and when**.
- A rejected dish stores **who rejected it, when and why**. The reason is required, and the owner can see it.
- Approval is for sharing a dish with others. The planner uses approved dishes, plus the menu owner's own dishes in any state.
- In the library, people see approved dishes and their own. A dish that isn't approved is also visible in the menus that contain it.
- Editing an approved dish returns it to Draft, so it needs approval again. Who approved it and when is cleared. Editing a rejected dish clears the rejection in the same way. Menus that already contain the dish keep it, and show the new recipe. Keeping the old version for others until the new one is approved comes later.

### Menus

- A menu has an **owner**: the user who created it.
- A menu can also be linked to the **people who eat from it**, one user for each of its number of people. A menu for 3 people can have up to 3 users.
- These links are optional. Places can stay empty.
- The owner gets place 1 when they create the menu. They can remove themselves, for example when they plan for others. They stay the owner either way.
- Each linked user has a **fixed place** in the menu: person 1, person 2 and so on. The calendar plans a dish for each person, and two people can get different dishes at the same meal, for example when leftovers run out.
- The app chooses the places: everyone gets the first free one. They keep it when someone else leaves. Only when the number of people is lowered can someone move to another place, and then the calendar is emptied anyway.
- The number of people can't be lower than the number of linked users. The message says how many have to be removed first.
- The owner links people by their **exact email addresses**, one or more at a time, so nobody can browse the users. They need an account first. When one of them can't be linked, nobody is. An invite link that can be shared comes later.
- Menus are private. Only the owner, the linked users and an administrator can see one.
- Linked users can't change the menu, but they can always remove themselves from it.
- Everyone who can see a menu also sees who is linked to it, with their email addresses.
- A user has at most one place in a menu, so linking them again changes nothing.
- A user can ask **what they eat on a given date**, in all menus they are linked to. They only get their own dishes, not those of the other people.

### Friends

Not built yet. Until then, the owner of a menu can link everyone who has an account.

- Users can link to one another, as **friends**. The other person has to accept first.
- You find a friend by their **exact email address**, so nobody can browse the users.
- The owner of a menu can only link their friends to it.
- When two people stop being friends, they keep their places in each other's menus. The owner can still remove someone, and everyone can leave.

### Roles

A user can have a role. An administrator may do anything, also with what others added.

| | Everyone signed in | `reviewer` | `admin` |
|---|---|---|---|
| Add dishes, change and delete their own | Yes | Yes | Yes |
| See all dishes that wait for approval | No | Yes | Yes |
| Approve and reject dishes, also their own | No | Yes | Yes |
| Change and delete dishes of others | No | No | Yes |
| Add products | Yes | Yes | Yes |
| Add measure units and meal types | No | No | Yes |
| Change and delete products, measure units and meal types | No | No | Yes |
| Give and take away roles | No | No | Yes |

The first administrator registers normally. Then we give them the role with a SQL script, `infra/main/first-admin.sql`, run once by hand.

Administrators can't take away their own `admin` role. So there is always at least one left.

Measure units and meal types are short lists that rarely change, and duplicates would spoil the shopping list later. That is why only an administrator adds them.

Nobody can delete something that is still in use, not even an administrator, because that would break the dishes and menus of others. The message says how many use it, for example "This product is used in 5 dishes".

### Deleting an account

People can delete their own account, which the app stores require too. Private things go, and shared things stay:

- Their menus are deleted, also for the people linked to them.
- Their approved dishes stay without an owner, and so do dishes that menus of others contain. Only an administrator can change those. Their other dishes are deleted.
- Their places in menus of others become empty.
- Where they approved or rejected a dish, the date stays and the user is removed.

## How we build it

- Accounts are kept in our own database with ASP.NET Core Identity. The web app signs in with a cookie and the mobile app with a token.
- Dishes and menus only store the id of a user. Core knows nothing about passwords or how people sign in, so the login can be replaced later.
- A link between a menu and a user stores the number of the place, in the table `MenuPerson`. Places without a user are not stored.
- Which user eats which dish follows from the menu: its calendar and the user's place. Dishes don't store it, because a dish is a shared recipe that many menus use, and the calendar can be generated again.
- Whether someone may change a dish or a menu depends on its owner, so the services in Application check that. For someone else, a menu looks like it doesn't exist.
- Each action has its own policy, which says which roles may do it. Controllers only name the policy, so a new role doesn't change them.
- The roles are part of the cookie and the token. A change counts after signing in again, or within an hour otherwise.
