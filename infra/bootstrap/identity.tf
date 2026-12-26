# The Azure account GitHub Actions signs in with. It has no password.
resource "azurerm_user_assigned_identity" "deploy" {
  name                = "id-pieceofcake-deploy"
  resource_group_name = azurerm_resource_group.bootstrap.name
  location            = azurerm_resource_group.bootstrap.location
}

# Who may sign in as this account: only jobs of our repo that run in its "production" environment.
resource "azurerm_federated_identity_credential" "github_production" {
  name                      = "github-production"
  user_assigned_identity_id = azurerm_user_assigned_identity.deploy.id

  issuer   = "https://token.actions.githubusercontent.com"
  subject  = "repo:KirilToshev/PieceOfCake:environment:production"
  audience = ["api://AzureADTokenExchange"]
}

# The Azure account CI uses to preview changes. It can only read, because it runs before anyone has approved the code.
resource "azurerm_user_assigned_identity" "plan" {
  name                = "id-pieceofcake-plan"
  resource_group_name = azurerm_resource_group.bootstrap.name
  location            = azurerm_resource_group.bootstrap.location
}

# Who may sign in as this account: only pull requests in our repo. GitHub gives no sign-in to pull requests from forks.
resource "azurerm_federated_identity_credential" "github_pull_request" {
  name                      = "github-pull-request"
  user_assigned_identity_id = azurerm_user_assigned_identity.plan.id

  issuer   = "https://token.actions.githubusercontent.com"
  subject  = "repo:KirilToshev/PieceOfCake:pull_request"
  audience = ["api://AzureADTokenExchange"]
}
