# Uses our GitHub CLI sign-in (gh auth login).
provider "github" {
  owner = "KirilToshev"
}

data "github_user" "owner" {
  username = "KirilToshev"
}

# Jobs that use this environment wait for approval. Azure trusts this exact name, see identity.tf.
resource "github_repository_environment" "production" {
  repository  = "PieceOfCake"
  environment = "production"

  reviewers {
    users = [data.github_user.owner.id]
  }

  # Without this, repository admins can skip the approval.
  can_admins_bypass = false

  # Only the branches listed below, instead of all of them.
  deployment_branch_policy {
    protected_branches     = false
    custom_branch_policies = true
  }
}

resource "github_repository_environment_deployment_policy" "main_only" {
  repository     = github_repository_environment.production.repository
  environment    = github_repository_environment.production.environment
  branch_pattern = "main"
}

# Tells the deploy job which account to sign in as. These are ids, not passwords.
# Saved as secrets so GitHub hides them in the logs, which are public.
resource "github_actions_environment_secret" "azure" {
  for_each = {
    AZURE_CLIENT_ID       = azurerm_user_assigned_identity.deploy.client_id
    AZURE_TENANT_ID       = azurerm_user_assigned_identity.deploy.tenant_id
    AZURE_SUBSCRIPTION_ID = data.azurerm_client_config.current.subscription_id
  }

  repository  = github_repository_environment.production.repository
  environment = github_repository_environment.production.environment
  secret_name = each.key
  value       = each.value
}

variable "our_ip_address" {
  description = "Our public IP address, so the database lets us in. Set it in terraform.tfvars, which stays out of git."
  type        = string
  sensitive   = true
}

# A secret, so GitHub hides it in the public logs.
resource "github_actions_environment_secret" "our_ip_address" {
  repository  = github_repository_environment.production.repository
  environment = github_repository_environment.production.environment
  secret_name = "OUR_IP_ADDRESS"
  value       = var.our_ip_address
}

# The same for the plan job in ci.yml. It doesn't use the production environment, so it can't see the secrets above.
resource "github_actions_secret" "plan" {
  for_each = {
    AZURE_PLAN_CLIENT_ID  = azurerm_user_assigned_identity.plan.client_id
    AZURE_TENANT_ID       = azurerm_user_assigned_identity.plan.tenant_id
    AZURE_SUBSCRIPTION_ID = data.azurerm_client_config.current.subscription_id
  }

  repository  = "PieceOfCake"
  secret_name = each.key
  value       = each.value
}

resource "github_actions_secret" "plan_our_ip_address" {
  repository  = "PieceOfCake"
  secret_name = "OUR_IP_ADDRESS"
  value       = var.our_ip_address
}
