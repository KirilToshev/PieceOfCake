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
