variable "resource_group_name" {
  description = "Resource group created by ../bootstrap."
  type        = string
}

variable "container_image" {
  description = "Image to run, including digest. Must be publicly pullable."
  type        = string
}
