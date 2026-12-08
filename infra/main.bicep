// Azure resources for the Reminder Engine demo: one Linux web app (API + scheduler + React UI) and one
// Azure SQL database. Deploy into an existing resource group; infra/setup-azure.sh does that for you.
//
//   az deployment group create -g rg-reminderengine -f infra/main.bicep \
//     -p sqlAdminLogin=<your Entra sign-in> sqlAdminObjectId=<your Entra object id>
//
// Defaults cost nothing: the App Service F1 plan and the Azure SQL Database free offer. No passwords exist
// anywhere: SQL accepts Microsoft Entra sign-ins only, and the web app signs in with its managed identity.

@description('Azure region for every resource. Defaults to the resource group\'s region.')
param location string = resourceGroup().location

@description('Region for the SQL server and database. Defaults to location; set it when that region isn\'t accepting new SQL servers (RegionDoesNotAllowProvisioning). The app reaching a database in a nearby region is fine for a demo.')
param sqlLocation string = location

@description('Web app name, which becomes <name>.azurewebsites.net. Must be globally unique.')
param appName string = 'reminderengine-${uniqueString(resourceGroup().id)}'

@description('SQL logical server name. Must be globally unique.')
param sqlServerName string = 'sql-reminderengine-${uniqueString(resourceGroup().id)}'

@description('App Service plan size. F1 is free but sleeps when idle and has no Always On; B1 (about US$13/month) runs the scheduler around the clock.')
@allowed([
  'F1'
  'B1'
])
param appServiceSku string = 'F1'

@description('Sign-in name (UPN) of the Microsoft Entra user who administers the SQL server: you.')
param sqlAdminLogin string

@description('Object id of that Entra user (az ad signed-in-user show --query id -o tsv).')
param sqlAdminObjectId string

@description('Database name.')
param databaseName string = 'ReminderEngine'

var isFree = appServiceSku == 'F1'

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'plan-${appName}'
  location: location
  kind: 'linux'
  sku: {
    name: appServiceSku
  }
  properties: {
    reserved: true // required for Linux plans
  }
}

resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: sqlServerName
  location: sqlLocation
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true // no SQL logins or passwords at all
      principalType: 'User'
      login: sqlAdminLogin
      sid: sqlAdminObjectId
      tenantId: subscription().tenantId
    }
  }
}

// Lets Azure services, including this web app, reach the server. Private networking (VNet integration and a
// private endpoint) would close this, but needs a paid plan; see "How I'd scale this" in the README.
resource allowAzureServices 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// The free offer: serverless General Purpose with 100,000 vCore seconds and 32 GB a month. When the
// allowance runs out the database pauses until next month instead of billing (AutoPause).
resource database 'Microsoft.Sql/servers/databases@2025-01-01' = {
  parent: sqlServer
  name: databaseName
  location: sqlLocation
  sku: {
    name: 'GP_S_Gen5_2'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 2
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368 // 32 GB, the free allowance
    zoneRedundant: false
    requestedBackupStorageRedundancy: 'Local'
  }
}

resource app 'Microsoft.Web/sites@2024-04-01' = {
  name: appName
  location: location
  kind: 'app,linux'
  identity: {
    type: 'SystemAssigned' // signs in to SQL; setup-azure.sh makes it a database user
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: !isFree // F1 doesn't offer Always On
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      http20Enabled: true
      appSettings: [
        {
          // No password: the app's managed identity signs in. Connect Timeout allows for a paused free
          // database waking up (up to about a minute); EF Core's retry-on-failure covers the rest.
          name: 'ConnectionStrings__ReminderEngine'
          value: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${databaseName};Authentication=Active Directory Managed Identity;Encrypt=True;Connect Timeout=90'
        }
        {
          name: 'Database__MigrateOnStartup'
          value: 'true'
        }
        {
          // The public demo has no sign-in, so real email would let anyone send mail from your account to
          // any address. The log notifier records the full message in the send log instead.
          name: 'Notifications__Email'
          value: 'Log'
        }
        {
          name: 'Notifications__Sms'
          value: 'Log'
        }
      ]
    }
  }
}

// Turn off username/password publishing. GitHub Actions deploys with a short-lived Entra token (OIDC).
resource scmBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01' = {
  parent: app
  name: 'scm'
  properties: {
    allow: false
  }
}

resource ftpBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01' = {
  parent: app
  name: 'ftp'
  properties: {
    allow: false
  }
}

output appName string = app.name
output appUrl string = 'https://${app.properties.defaultHostName}'
output appId string = app.id
output sqlServerName string = sqlServer.name
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = database.name
