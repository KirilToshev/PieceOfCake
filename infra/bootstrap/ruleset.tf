# main is the released version: it only changes through pull requests with green checks.
# Nobody can bypass this, not even us.
resource "github_repository_ruleset" "protect_main" {
  repository  = "PieceOfCake"
  name        = "Protect main push"
  target      = "branch"
  enforcement = "active"

  conditions {
    ref_name {
      include = ["refs/heads/main"]
      exclude = []
    }
  }

  rules {
    # No deleting the branch, and no force pushes.
    deletion         = true
    non_fast_forward = true

    # No approvals needed, because GitHub doesn't let us approve our own pull requests.
    pull_request {
      required_approving_review_count = 0
      allowed_merge_methods           = ["merge", "squash", "rebase"]
    }

    required_status_checks {
      # The names of the jobs in ci.yml and plan.yml. Renaming one there blocks every merge until it is renamed here too.
      dynamic "required_check" {
        for_each = ["Build and test", "Build images", "Check Terraform", "Plan Azure changes"]

        content {
          context        = required_check.value
          integration_id = 15368 # GitHub Actions, so nothing else can report these checks.
        }
      }
    }
  }
}
