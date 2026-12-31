# Web app

These rules also apply to `Presentation/PieceOfCake.Client`.

- A `.razor` file only draws and passes on clicks. What it shows and does goes in a view model in `PieceOfCake.Client`, so the mobile app can use it too.
- View models use `CommunityToolkit.Mvvm`: `[ObservableProperty]` for values and `[RelayCommand]` for actions. They get data through `ApiClient`, which returns a `Result` with a text for the user.
- Every page needs a signed-in user, unless it has `[AllowAnonymous]`. That only decides what people see. The API does the real check.
- Texts go in `AppTexts.resx` and `AppTexts.bg.resx`. The server picks the language: the one the user chose with the flags at the top, or else the one of the browser. A new choice loads the page again, because a running app can't change its language.
- The pages and files must load without the database, because the free one sleeps. So the login cookie is only sent to `/api`.
- Blazor removes unused code when it is published. After adding a package, also try the web app from the Docker image.
