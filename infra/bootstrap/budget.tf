variable "budget_alert_email" {
  description = "Gets the budget alerts. Set it in terraform.tfvars, which stays out of git."
  type        = string
}

# Warns by email, but doesn't stop the spending. Covers the whole subscription, in euros.
resource "azurerm_consumption_budget_subscription" "monthly" {
  name            = "PieceOfCake_Budget"
  subscription_id = "/subscriptions/${data.azurerm_client_config.current.subscription_id}"

  amount     = 10
  time_grain = "Monthly"

  time_period {
    # Must be the first day of a month. Ends after 10 years by default.
    start_date = "2026-12-01T00:00:00Z"
  }

  # Thresholds are percentages of the amount.
  notification {
    operator       = "GreaterThan"
    threshold      = 50
    contact_emails = [var.budget_alert_email]
  }

  notification {
    operator       = "GreaterThan"
    threshold      = 100
    contact_emails = [var.budget_alert_email]
  }

  # Azure expects this month to end above the amount.
  notification {
    operator       = "GreaterThan"
    threshold      = 100
    threshold_type = "Forecasted"
    contact_emails = [var.budget_alert_email]
  }
}
