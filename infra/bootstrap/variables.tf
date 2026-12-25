variable "location" {
  description = "Azure region for all resources."
  type        = string
}

variable "main_state_container_id" {
  description = "Resource ID of the storage container that holds the state of ../main."
  type        = string
}

variable "github_repository" {
  description = "GitHub repository as owner/name. Case-sensitive."
  type        = string
  default     = "KirilToshev/PieceOfCake"
}

variable "github_branch" {
  description = "Only workflows running on this branch can sign in to Azure."
  type        = string
  default     = "main"
}

variable "budget_email" {
  description = "Email for budget alerts. Empty means no budget."
  type        = string
  default     = ""
}

variable "budget_amount" {
  description = "Monthly budget in the billing currency of the subscription."
  type        = number
  default     = 1
}
