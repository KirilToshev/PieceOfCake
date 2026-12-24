# TODO

## Next: one complete flow

- [ ] Reference Core from DAL, then add EF Core mappings to `PocDbContext`
- [ ] Implement the repositories and `IUnitOfWork`
- [ ] Add the first migration
- [ ] Register services and localization in `Program.cs`
- [ ] Add controllers for products, measure units, meal types, dishes and menus
- [ ] Remove the `WeatherForecast` template code

## Known issues

- [ ] `Menu.GenerateCalendar` ignores dish state, so unapproved dishes can end up in menus
- [x] `DishesQueues.Create` throws when there are no matching dishes, instead of returning a failure
- [x] `DishService.UpdateAsync` does not await `SaveAsync`
- [x] `MenuService.GenerateDishesListAsync` returns the `Menu` entity instead of a DTO
- [x] `HasUniqueValuesOnly` returns true when there are duplicates; callers rely on this, so rename it
- [x] Tests fail at random: `DishFakes.Create` and one test in `DishServiceTests` use a random byte as serving size, and 255 is invalid

## Later

- [ ] Expose dish approval (submit, approve, reject) through a service, with a rejection reason
- [ ] Menu summary and shopping list
- [ ] Diet-based menus: high-protein, vegetarian, low-carb
- [ ] Specification pattern for repository queries
- [ ] User accounts, and meals linked to people

## Open questions

- [ ] Is this for a single household or a shared community library? This decides whether approval is needed.
