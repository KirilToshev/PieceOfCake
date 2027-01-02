# Menus

How the app plans a menu, and how it should get better at it. Agreed on 2027-01-01. Shuffle and choose is built, the rest is not. Add new questions here until they are answered. The steps are in [TODO.md](../TODO.md), and who can see and change a menu is in [users.md](users.md#menus).

The main idea of the app is to free people from having to decide, every single day, what to eat. Every setting is one more decision, so people set things like their calories once, and each new menu uses them.

## How it works now

`Menu.Shuffle` loads the public dishes and the private ones of the menu's owner. `DefaultMenuCalculationStrategy` then goes through each day, meal and person that has no dish yet. They first get what is left of an earlier dish that suits the meal, the oldest first. Without leftovers, the next dish is cooked. Chance decides which one, see the order [below](#shuffle-and-choose).

What people still have to correct themselves:

- With 3 or 4 people, about 70% of the meals have two dishes, so someone has to cook twice. This was tried with the starting dishes.

## Shuffle and choose

People build their menu by shuffling until they like all of it:

1. The app proposes a menu with random dishes.
2. The user selects the dishes they like.
3. They shuffle again. The selected dishes stay on their day, and others replace the rest.
4. They repeat this until the menu is what they want.

- Without any selected dish, a shuffle makes a whole new menu.
- To replace **only one dish on one day**, they press "Shuffle" next to it. Everything else stays, also what isn't selected.
- It gets better with a larger library. There are only two starting dishes for breakfast, so a shuffle can't change much there.

The rules:

- People select a **dish on one day**. It stays in all its meals of that day, and can be replaced on the others.
- The **leftovers** of a dish that stays are planned first, so they aren't wasted. This also counts for the days before today. So the dish can come back on the next day, although nobody selected it there. To get rid of it, people press "Shuffle" next to it.
- Leftovers go to the **first free meal** that suits them, and aren't saved for a later day. So when the same dish is also selected two days later, it is cooked again for that day.
- "Shuffle" next to a dish replaces it in all its meals of that day. Everyone who ate it gets the same new dish, unless that doesn't suit one of the meals. Leftovers of other dishes don't come first there, because the same dish would then come back each time. The new dish isn't selected, so people can press again.
- When people eat different dishes at a meal, the user can **apply one of them to everyone**. It is selected then. When it has fewer servings than there are people, it is cooked as often as needed, and the next shuffle plans what is left.
- Decided on 2027-01-02, for now: how leftovers work. The other option was to replace the dish on all other days, and not plan its leftovers.
- A dish that wasn't selected only **comes back** in the next shuffle when there are no other dishes left for that meal. Otherwise people keep seeing what they just refused. So each shuffle takes the dishes for a meal in this order, and starts again when all of them had their turn:
  1. dishes that aren't in the menu
  2. dishes that are in it anyway: the selected ones, and those of the days before today
  3. the ones that people just refused, also when they stay on another day. They do get a turn, because in a small library the same dish would otherwise be there all week.
- The menu is only **saved when the user accepts it**, so the others in the menu don't see every attempt on their first page.
- People can **shuffle again later**, also when the menu has already started. The days before today stay as they are. All dishes are selected then, because people chose them before. So they only clear what they don't want.

How it works:

- `POST /api/menus/{id}/calendar/shuffle` answers with a proposal and saves nothing. The app sends back what it shows, with the selected dishes or the only one to replace, for the next one. So the server doesn't have to remember proposals, but one is gone when people leave the page.
- `PUT /api/menus/{id}/calendar` saves the proposal. It only accepts dishes that are public, belong to the owner, or are in the menu already. Otherwise someone could open the private recipes of others by adding them to a menu.
- The app sends the date of today, because it can already be tomorrow for the server.
- `POST /api/menus/{id}/calendar` fills and saves the whole menu at once. The web app doesn't use it anymore.

## Later: one algorithm with rules

There is one algorithm, with rules that can be switched on together. A separate strategy for each idea would need another one for each combination. A rule does one of two things:

- it **forbids** a dish, for example because it takes more than 30 minutes
- it gives a dish a **score**, for example a lower one because people ate it last week.

The dish with the best score wins, and chance decides between equal ones. So the shuffle stays useful. `MenuType` can go then, because nothing uses it.

Sometimes no menu follows all rules. The app then shows the closest one, and says which rule it breaks.

### Keep a meal together

Everyone eats the same dish at a meal when possible, without having to apply it to everyone each time. To decide: whether the app then also cooks a dish more than once when it has too few servings, and what happens with leftovers that are not enough for everyone.

### Variety, favourites and leftover ingredients

- **Variety**: avoid the dishes that people ate in the last weeks. This needs no new data, so it is the first rule.
- **Favourites**: dishes that people like come back more often.
- **Use up ingredients**: prefer dishes that share products, so less is thrown away.

### Cooking time

A dish says how long it takes, and a menu how much time the person who cooks has.

- Leftovers take almost no time, so cooking once for two days becomes an advantage.
- Working days and weekends need different limits.

### Measure units and the shopping list

A measure unit is only a name now, so the app doesn't know how many grams one onion or a spoon of oil has. The shopping list, calories and prices all need that, so it comes before them. The grams of "1 pcs" are different for each product.

The shopping list adds up the products of all dishes in a menu.

### Calories and nutrition

Products get their calories, protein, carbohydrates and fat per 100 g, and the app adds them up for each dish. Calories follow mostly from the other three, so this is one feature. High-protein and low-carb menus come with it.

- **Different portions, not different dishes.** Everyone eats the same dish, but one person gets 1.5 servings and another 0.75. So the calendar has to store a portion for each person.
- Each user sets their calories for a day. The menu aims for a range around that number, because with only a maximum, meals that are far too small would also be fine.
- To decide: what happens with products without these values, who sets the calories of someone without an account, and who can see the calories of a user.

### Budget

Products get a price, and a menu a budget. It comes last, because prices differ for each shop and country and are soon out of date, so a shared library can't have one price for everyone. To decide: whether cheap, normal and expensive are enough.

## Only an idea

Not planned, and not to be built until we agree on it:

- **Allergies, diets and disliked food** for each person, such as no nuts, vegetarian, or no mushrooms. Nobody may rely on the app for an allergy when the products of a dish can be incomplete or wrong.
