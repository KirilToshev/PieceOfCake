# Menus

How the app plans a menu, and how it should get better at it. Agreed on 2027-01-01, and nothing of it is built yet. Add new questions here until they are answered. The steps are in [TODO.md](../TODO.md), and who can see and change a menu is in [users.md](users.md#menus).

The main idea of the app is to free people from having to decide, every single day, what to eat. Every setting is one more decision, so people set things like their calories once, and each new menu uses them.

## How it works now

`Menu.GenerateCalendar` loads the public dishes and the private ones of the menu's owner. `DefaultMenuCalculationStrategy` then goes through each day, meal and person, and gives out the servings of one dish before it takes the next. So leftovers carry into later meals.

What people still have to correct themselves:

- Nothing sets the order of the dishes, so in practice every menu starts with the same ones.
- With 3 or 4 people, about 70% of the meals have two dishes, so someone has to cook twice. This was tried with the starting dishes.
- Once the calendar is full, nobody can replace a dish they don't like.

## First improvement: shuffle and choose

People build their menu by shuffling until they like all of it:

1. The app proposes a menu with random dishes.
2. The user selects the dishes they like.
3. They shuffle again. The selected dishes stay, and random ones replace all the others.
4. They repeat this until the menu is what they want.

- Without any selected dish, a shuffle makes a whole new menu.
- To replace only one dish, they select all the others. So this needs no separate button to swap a dish.
- It gets better with a larger library. There are only two starting dishes for breakfast, so a shuffle can't change much there.

The rules:

- People select a **dish in the whole menu**, not a single meal. It stays in all its meals, also where its leftovers are eaten, on the same days.
- A dish that wasn't selected only **comes back** in the next shuffle when there are no other dishes left for that meal. Otherwise people keep seeing what they just refused.
- The menu is only **saved when the user accepts it**, so the others in the menu don't see every attempt on their first page.
- People can **shuffle again later**, also when the menu has already started. The days before today stay as they are.

## Later: one algorithm with rules

There is one algorithm, with rules that can be switched on together. A separate strategy for each idea would need another one for each combination. A rule does one of two things:

- it **forbids** a dish, for example because it takes more than 30 minutes
- it gives a dish a **score**, for example a lower one because people ate it last week.

The dish with the best score wins, and chance decides between equal ones. So the shuffle stays useful. `MenuType` can go then, because nothing uses it.

Sometimes no menu follows all rules. The app then shows the closest one, and says which rule it breaks.

### Keep a meal together

Everyone eats the same dish at a meal when possible. To decide: what happens when a dish has fewer servings than there are people, for example cooking it twice, and with leftovers that are not enough for everyone.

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
