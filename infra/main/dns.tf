# The DNS records of our domain, which we bought at Cloudflare. DNS is public, so nothing here is secret.

# Signs in with the token in CLOUDFLARE_API_TOKEN. The pipelines set it from a GitHub secret.
# Not a Terraform variable, so it can't end up in the state by accident.
provider "cloudflare" {}

data "cloudflare_zone" "main" {
  filter = {
    name = "piece-of-cake.app"
  }
}

# Proves to Mailjet, which sends our emails, that the domain is ours.
resource "cloudflare_dns_record" "mailjet_ownership" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "TXT"
  name    = "mailjet._d3516cde.${data.cloudflare_zone.main.name}"
  content = "\"d3516cde90417822040dec98d8cab668\"" # Cloudflare keeps texts between quotes.
  ttl     = 1                                      # Automatic
}

# SPF: only Mailjet's servers may send emails for our domain. A domain can only have one SPF record,
# so another service that sends emails has to be added to this one.
resource "cloudflare_dns_record" "spf" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "TXT"
  name    = data.cloudflare_zone.main.name
  content = "\"v=spf1 include:spf.mailjet.com ~all\""
  ttl     = 1
}

locals {
  # The public half of a pair of keys. Mailjet keeps the other half and signs our emails with it.
  mailjet_dkim = "k=rsa; p=MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA21qHz21kIz3R8NGakQ1O3vTPU4ZMrMUi8n+evgXigXN3urQ9B6qrdyKI4aeEZP8mLJ9KmCTMkdTO3VH4b8Gg1xGeKeO2ewDISyag08ATnA4AidSreZFjhvmNMJXqXh/xVmLrX1TW0K7DMrWHSQ5DOVztRGwZIpeuJq+F3GT7kI04Duy0/+JeplgzKokGErzftBxstak5wwqesxKGbSmUx6jqwT7ON9eWNlnPpV7rjvT6B5KrHnkO/nAzoCo1TPCAebmU1WrGbXHJPVcCXnIs0k2juGsmz6ANVW2UjLRNhSpjn88moMn7Egl3UFuD4m+K5haprpyEUZ/IZGKz+kXNFQIDAQAB"
}

# DKIM: with this key, others can check that an email really comes from us and wasn't changed on the way.
resource "cloudflare_dns_record" "mailjet_dkim" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "TXT"
  name    = "mailjet._domainkey.${data.cloudflare_zone.main.name}"
  # DNS allows 255 characters per text, so this makes several, each between quotes. Readers put them together again.
  content = join(" ", [for part in regexall(".{1,255}", local.mailjet_dkim) : "\"${part}\""])
  ttl     = 1
}

# DMARC: others should refuse emails that fail the checks above, so nobody can send emails in our name.
# Before another service sends emails for us, let it sign them with its own DKIM key. Otherwise they are refused too.
resource "cloudflare_dns_record" "dmarc" {
  zone_id = data.cloudflare_zone.main.zone_id
  type    = "TXT"
  name    = "_dmarc.${data.cloudflare_zone.main.name}"
  content = "\"v=DMARC1; p=reject\""
  ttl     = 1
}
