#!/usr/bin/env bash
# One-time Azure setup for the Reminder Engine demo. Safe to run again: each step reuses what exists.
#
#   az login                      # once, as the account that owns the subscription
#   ./infra/setup-azure.sh        # from the repository root
#
# It creates, in order:
#   1. a resource group, and in it the web app, App Service plan, SQL server and free database (infra/main.bicep);
#   2. a database user for the web app's managed identity, so the app can sign in to SQL without a password;
#   3. a Microsoft Entra app that GitHub Actions signs in as through OIDC (no client secret), allowed to deploy
#      to this one web app and nothing else;
#   4. the GitHub "production" environment and the repository variables the deploy job reads.
#
# Needs: a pay-as-you-go subscription (free trials have no App Service quota, even for F1).
# Azure CLI (brew install azure-cli). Optional: go-sqlcmd (brew install sqlcmd) for step 2 and the
# GitHub CLI (brew install gh, then gh auth login) for step 4; without them the script prints what to do by hand.
#
# To remove everything later:  az group delete -n "$RESOURCE_GROUP"  and  az ad app delete --id <client id>
set -euo pipefail

RESOURCE_GROUP="${RESOURCE_GROUP:-rg-reminderengine}"
LOCATION="${LOCATION:-canadacentral}"
# Some regions stop accepting new SQL servers for new subscriptions; set SQL_LOCATION (e.g. westus2) if so.
SQL_LOCATION="${SQL_LOCATION:-$LOCATION}"
GITHUB_REPO="${GITHUB_REPO:-kevinkietly/ReminderEngine}"
DEPLOY_APP_NAME="${DEPLOY_APP_NAME:-reminderengine-github-deploy}"
GITHUB_ENVIRONMENT="production"

step() { printf '\n\033[1m==> %s\033[0m\n' "$*"; }

cd "$(dirname "$0")/.."

step "Checking your Azure sign-in"
SUBSCRIPTION_ID="$(az account show --query id -o tsv)"
TENANT_ID="$(az account show --query tenantId -o tsv)"
ADMIN_OBJECT_ID="$(az ad signed-in-user show --query id -o tsv)"
ADMIN_LOGIN="$(az ad signed-in-user show --query userPrincipalName -o tsv)"
echo "Subscription $(az account show --query name -o tsv) ($SUBSCRIPTION_ID), signed in as $ADMIN_LOGIN"

step "Registering the resource providers (first use of a subscription only)"
az provider register --namespace Microsoft.Web --wait
az provider register --namespace Microsoft.Sql --wait

step "1/4 Resource group $RESOURCE_GROUP and resources (infra/main.bicep), about 3 to 5 minutes"
az group create -n "$RESOURCE_GROUP" -l "$LOCATION" -o none
az deployment group create \
  -g "$RESOURCE_GROUP" -n reminderengine \
  -f infra/main.bicep \
  -p sqlAdminLogin="$ADMIN_LOGIN" sqlAdminObjectId="$ADMIN_OBJECT_ID" sqlLocation="$SQL_LOCATION" \
  -o none
out() { az deployment group show -g "$RESOURCE_GROUP" -n reminderengine --query "properties.outputs.$1.value" -o tsv; }
WEBAPP_NAME="$(out appName)"
WEBAPP_ID="$(out appId)"
WEBAPP_URL="$(out appUrl)"
SQL_SERVER="$(out sqlServerName)"
SQL_FQDN="$(out sqlServerFqdn)"
DATABASE="$(out databaseName)"
echo "Web app $WEBAPP_NAME ($WEBAPP_URL), SQL server $SQL_FQDN, database $DATABASE"

step "2/4 Database user for the web app's managed identity"
# The app runs migrations at startup, so it needs to create tables: db_owner on this one database.
GRANT_SQL="IF DATABASE_PRINCIPAL_ID(N'$WEBAPP_NAME') IS NULL CREATE USER [$WEBAPP_NAME] FROM EXTERNAL PROVIDER; ALTER ROLE db_owner ADD MEMBER [$WEBAPP_NAME];"
if command -v sqlcmd >/dev/null 2>&1; then
  MY_IP="$(curl -fsS https://api.ipify.org)"
  echo "Opening the SQL firewall to your IP ($MY_IP) for this step only"
  az sql server firewall-rule create -g "$RESOURCE_GROUP" -s "$SQL_SERVER" -n setup-script \
    --start-ip-address "$MY_IP" --end-ip-address "$MY_IP" -o none
  # The free database may be paused; the first connection wakes it, which can take up to a minute.
  sqlcmd -S "$SQL_FQDN" -d "$DATABASE" --authentication-method ActiveDirectoryDefault -l 90 -b -Q "$GRANT_SQL"
  az sql server firewall-rule delete -g "$RESOURCE_GROUP" -s "$SQL_SERVER" -n setup-script -o none
  echo "Done: $WEBAPP_NAME is a db_owner of $DATABASE"
else
  cat <<MSG
go-sqlcmd isn't installed, so do this step in the portal (about a minute):
  Azure portal > SQL databases > $DATABASE > Query editor > "Continue as $ADMIN_LOGIN"
  (if it asks, allow your IP address in the firewall), then run:

    $GRANT_SQL

MSG
  read -r -p "Press Enter once that has run... " _
fi

step "3/4 Entra app for GitHub Actions (OIDC, no secret)"
CLIENT_ID="$(az ad app list --display-name "$DEPLOY_APP_NAME" --query '[0].appId' -o tsv)"
if [ -z "$CLIENT_ID" ]; then
  CLIENT_ID="$(az ad app create --display-name "$DEPLOY_APP_NAME" --query appId -o tsv)"
fi
SP_OBJECT_ID="$(az ad sp show --id "$CLIENT_ID" --query id -o tsv 2>/dev/null || az ad sp create --id "$CLIENT_ID" --query id -o tsv)"

# Trust GitHub's tokens only for jobs in this repository that run in the "production" environment.
# GitHub puts the repository in the token's subject either by name (repo:owner/name:...) or, for newer
# repositories, by name and immutable id (repo:owner@<owner id>/name@<repo id>:...), so a renamed or
# re-created repository can't inherit the trust. Register both forms; only the matching one is ever used.
SUBJECTS="repo:$GITHUB_REPO:environment:$GITHUB_ENVIRONMENT"
if command -v gh >/dev/null 2>&1 && gh auth status >/dev/null 2>&1; then
  OWNER_ID="$(gh api "repos/$GITHUB_REPO" --jq .owner.id)"
  REPO_ID="$(gh api "repos/$GITHUB_REPO" --jq .id)"
  SUBJECTS="$SUBJECTS repo:${GITHUB_REPO%%/*}@$OWNER_ID/${GITHUB_REPO#*/}@$REPO_ID:environment:$GITHUB_ENVIRONMENT"
fi
n=0
for SUBJECT in $SUBJECTS; do
  n=$((n + 1))
  if [ -z "$(az ad app federated-credential list --id "$CLIENT_ID" --query "[?subject=='$SUBJECT'].name" -o tsv)" ]; then
    az ad app federated-credential create --id "$CLIENT_ID" --parameters "{
      \"name\": \"github-$GITHUB_ENVIRONMENT-$n\",
      \"issuer\": \"https://token.actions.githubusercontent.com\",
      \"subject\": \"$SUBJECT\",
      \"audiences\": [\"api://AzureADTokenExchange\"]
    }" -o none
  fi
done

# Least privilege: deploy to this one web app, nothing else in the subscription.
az role assignment create --assignee-object-id "$SP_OBJECT_ID" --assignee-principal-type ServicePrincipal \
  --role "Website Contributor" --scope "$WEBAPP_ID" -o none
echo "GitHub Actions signs in as $DEPLOY_APP_NAME ($CLIENT_ID), trusted for: $SUBJECTS"

step "4/4 GitHub environment and variables"
# These are identifiers, not secrets: the federated credential above is what grants access.
if command -v gh >/dev/null 2>&1 && gh auth status >/dev/null 2>&1; then
  gh api -X PUT "repos/$GITHUB_REPO/environments/$GITHUB_ENVIRONMENT" --silent
  gh variable set AZURE_CLIENT_ID --repo "$GITHUB_REPO" --body "$CLIENT_ID"
  gh variable set AZURE_TENANT_ID --repo "$GITHUB_REPO" --body "$TENANT_ID"
  gh variable set AZURE_SUBSCRIPTION_ID --repo "$GITHUB_REPO" --body "$SUBSCRIPTION_ID"
  gh variable set AZURE_WEBAPP_NAME --repo "$GITHUB_REPO" --body "$WEBAPP_NAME"
  echo "Set the production environment and four repository variables on $GITHUB_REPO"
else
  cat <<MSG
The GitHub CLI isn't signed in, so add these by hand:
  GitHub > $GITHUB_REPO > Settings > Environments > New environment: $GITHUB_ENVIRONMENT
  GitHub > $GITHUB_REPO > Settings > Secrets and variables > Actions > Variables tab > New repository variable:
    AZURE_CLIENT_ID        $CLIENT_ID
    AZURE_TENANT_ID        $TENANT_ID
    AZURE_SUBSCRIPTION_ID  $SUBSCRIPTION_ID
    AZURE_WEBAPP_NAME      $WEBAPP_NAME
MSG
fi

step "Done"
cat <<MSG
Next: GitHub > Actions > CI > Run workflow (branch main), or push to main. The "Deploy to Azure" job
publishes the app and checks $WEBAPP_URL/health. The first request after the app or the database has
been idle takes up to a minute while they wake up.
MSG
