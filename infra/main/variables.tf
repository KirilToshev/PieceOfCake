variable "resource_group_name" {
  description = "Resource group created by ../bootstrap."
  type        = string
}

variable "allowed_ip_range" {
  description = "The only addresses that can reach the API, in CIDR notation. Required while the API has no login."
  type        = string

  validation {
    condition     = can(cidrhost(var.allowed_ip_range, 0)) && !endswith(var.allowed_ip_range, "/0")
    error_message = "Set the API_ALLOWED_IP_RANGE secret to a range such as 203.0.113.7/32."
  }
}

variable "container_image" {
  description = "Image to run, including digest. Must be publicly pullable."
  type        = string
}
