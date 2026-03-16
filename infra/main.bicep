// Fraud Detection & Account Closure Automation - Azure Infrastructure
// Deploy with: az deployment group create --resource-group <rg> --template-file main.bicep

@description('The location for all resources')
param location string = resourceGroup().location

@description('Environment name (dev, staging, prod)')
@allowed(['dev', 'staging', 'prod'])
param environment string = 'dev'

@description('Base name for resources')
param baseName string = 'frauddetect'

var uniqueSuffix = uniqueString(resourceGroup().id)
var namePrefix = '${baseName}-${environment}'

// ============================================================
// Azure Cosmos DB (Account Profiles, Behavioral History, Risk Scores)
// ============================================================
resource cosmosAccount 'Microsoft.DocumentDB/databaseAccounts@2024-05-15' = {
  name: '${namePrefix}-cosmos-${uniqueSuffix}'
  location: location
  kind: 'GlobalDocumentDB'
  properties: {
    databaseAccountOfferType: 'Standard'
    consistencyPolicy: {
      defaultConsistencyLevel: 'Session'
    }
    locations: [
      {
        locationName: location
        failoverPriority: 0
        isZoneRedundant: environment == 'prod'
      }
    ]
    enableAutomaticFailover: environment == 'prod'
    capabilities: [
      {
        name: 'EnableServerless'
      }
    ]
  }
}

resource cosmosDatabase 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases@2024-05-15' = {
  parent: cosmosAccount
  name: 'FraudDetection'
  properties: {
    resource: {
      id: 'FraudDetection'
    }
  }
}

var containers = [
  { name: 'AccountProfiles', partitionKey: '/AccountId' }
  { name: 'FraudCases', partitionKey: '/AccountId' }
  { name: 'RiskAssessments', partitionKey: '/AccountId' }
  { name: 'ReviewTasks', partitionKey: '/AccountId' }
]

resource cosmosContainers 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2024-05-15' = [
  for container in containers: {
    parent: cosmosDatabase
    name: container.name
    properties: {
      resource: {
        id: container.name
        partitionKey: {
          paths: [container.partitionKey]
          kind: 'Hash'
        }
        indexingPolicy: {
          indexingMode: 'consistent'
          automatic: true
        }
      }
    }
  }
]

// ============================================================
// Azure SQL Database (Transactional Records, Audit Logs)
// ============================================================
resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: '${namePrefix}-sql-${uniqueSuffix}'
  location: location
  properties: {
    administratorLogin: 'sqladmin'
    administratorLoginPassword: 'REPLACE_WITH_KEYVAULT_REF'
    minimalTlsVersion: '1.2'
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'FraudDetectionDb'
  location: location
  sku: {
    name: environment == 'prod' ? 'S3' : 'S0'
    tier: 'Standard'
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
    maxSizeBytes: 268435456000
  }
}

// ============================================================
// Azure Service Bus (Event-Driven Agent Communication)
// ============================================================
resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' = {
  name: '${namePrefix}-sb-${uniqueSuffix}'
  location: location
  sku: {
    name: environment == 'prod' ? 'Premium' : 'Standard'
    tier: environment == 'prod' ? 'Premium' : 'Standard'
  }
}

var queues = [
  'transaction-ingestion'
  'fraud-alerts'
  'action-execution'
  'account-closures'
  'dead-letter'
]

resource serviceBusQueues 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = [
  for queueName in queues: {
    parent: serviceBusNamespace
    name: queueName
    properties: {
      maxDeliveryCount: 10
      deadLetteringOnMessageExpiration: true
      defaultMessageTimeToLive: 'P14D'
      lockDuration: 'PT5M'
      enablePartitioning: environment == 'prod'
    }
  }
]

// ============================================================
// Azure Event Hubs (Real-Time Transaction Ingestion)
// ============================================================
resource eventHubNamespace 'Microsoft.EventHub/namespaces@2024-01-01' = {
  name: '${namePrefix}-eh-${uniqueSuffix}'
  location: location
  sku: {
    name: environment == 'prod' ? 'Standard' : 'Basic'
    tier: environment == 'prod' ? 'Standard' : 'Basic'
    capacity: environment == 'prod' ? 4 : 1
  }
}

resource eventHub 'Microsoft.EventHub/namespaces/eventhubs@2024-01-01' = {
  parent: eventHubNamespace
  name: 'transactions'
  properties: {
    partitionCount: environment == 'prod' ? 32 : 4
    messageRetentionInDays: environment == 'prod' ? 7 : 1
  }
}

// ============================================================
// Azure OpenAI Service (GPT-4o for Decision Agent)
// ============================================================
resource openAIAccount 'Microsoft.CognitiveServices/accounts@2024-04-01-preview' = {
  name: '${namePrefix}-oai-${uniqueSuffix}'
  location: location
  kind: 'OpenAI'
  sku: {
    name: 'S0'
  }
  properties: {
    customSubDomainName: '${namePrefix}-oai-${uniqueSuffix}'
    publicNetworkAccess: 'Enabled'
  }
}

resource gpt4oDeployment 'Microsoft.CognitiveServices/accounts/deployments@2024-04-01-preview' = {
  parent: openAIAccount
  name: 'gpt-4o'
  sku: {
    name: 'Standard'
    capacity: environment == 'prod' ? 80 : 10
  }
  properties: {
    model: {
      format: 'OpenAI'
      name: 'gpt-4o'
      version: '2024-08-06'
    }
  }
}

// ============================================================
// Azure AI Search (RAG - Fraud Case Knowledge Base)
// ============================================================
resource searchService 'Microsoft.Search/searchServices@2024-03-01-preview' = {
  name: '${namePrefix}-search-${uniqueSuffix}'
  location: location
  sku: {
    name: environment == 'prod' ? 'standard' : 'basic'
  }
  properties: {
    replicaCount: environment == 'prod' ? 3 : 1
    partitionCount: 1
    semanticSearch: 'standard'
  }
}

// ============================================================
// Azure Storage (Blob - Reports, Archives)
// ============================================================
resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: '${baseName}${environment}st${uniqueSuffix}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: environment == 'prod' ? 'Standard_GRS' : 'Standard_LRS'
  }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    encryption: {
      services: {
        blob: { enabled: true }
      }
      keySource: 'Microsoft.Storage'
    }
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storageAccount
  name: 'default'
}

var blobContainers = ['fraud-reports', 'fraud-archive']

resource blobContainerResources 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = [
  for containerName in blobContainers: {
    parent: blobService
    name: containerName
    properties: {
      publicAccess: 'None'
    }
  }
]

// ============================================================
// Azure Key Vault (Secrets Management)
// ============================================================
resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${namePrefix}-kv-${uniqueSuffix}'
  location: location
  properties: {
    sku: {
      family: 'A'
      name: 'standard'
    }
    tenantId: subscription().tenantId
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
  }
}

// ============================================================
// Azure Communication Services (Email/SMS Notifications)
// ============================================================
resource communicationService 'Microsoft.Communication/communicationServices@2023-06-01-preview' = {
  name: '${namePrefix}-comm-${uniqueSuffix}'
  location: 'global'
  properties: {
    dataLocation: 'United States'
  }
}

// ============================================================
// Application Insights + Log Analytics (Distributed Tracing)
// ============================================================
resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${namePrefix}-logs-${uniqueSuffix}'
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: environment == 'prod' ? 90 : 30
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${namePrefix}-ai-${uniqueSuffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
  }
}

// ============================================================
// Azure Container Apps (Horizontal Scaling for API)
// ============================================================
resource containerAppEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${namePrefix}-cae-${uniqueSuffix}'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

resource containerApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${namePrefix}-api'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    managedEnvironmentId: containerAppEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'
        corsPolicy: {
          allowedOrigins: ['*']
        }
      }
      secrets: [
        {
          name: 'cosmos-connection'
          value: cosmosAccount.listConnectionStrings().connectionStrings[0].connectionString
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'fraud-detection-api'
          image: 'mcr.microsoft.com/dotnet/aspnet:8.0'
          resources: {
            cpu: json(environment == 'prod' ? '2.0' : '0.5')
            memory: environment == 'prod' ? '4Gi' : '1Gi'
          }
        }
      ]
      scale: {
        minReplicas: environment == 'prod' ? 3 : 1
        maxReplicas: environment == 'prod' ? 30 : 5
        rules: [
          {
            name: 'http-rule'
            http: {
              metadata: {
                concurrentRequests: '100'
              }
            }
          }
          {
            name: 'queue-rule'
            custom: {
              type: 'azure-servicebus'
              metadata: {
                queueName: 'transaction-ingestion'
                messageCount: '50'
              }
              auth: [
                {
                  secretRef: 'cosmos-connection'
                  triggerParameter: 'connection'
                }
              ]
            }
          }
        ]
      }
    }
  }
}

// ============================================================
// Azure Function App (Durable Functions Orchestrator)
// ============================================================
resource functionAppPlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: '${namePrefix}-func-plan-${uniqueSuffix}'
  location: location
  sku: {
    name: environment == 'prod' ? 'EP2' : 'Y1'
    tier: environment == 'prod' ? 'ElasticPremium' : 'Dynamic'
  }
  properties: {
    reserved: true
  }
}

resource functionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: '${namePrefix}-func-${uniqueSuffix}'
  location: location
  kind: 'functionapp,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: functionAppPlan.id
    siteConfig: {
      linuxFxVersion: 'DOTNET-ISOLATED|8.0'
      appSettings: [
        { name: 'AzureWebJobsStorage', value: storageAccount.properties.primaryEndpoints.blob }
        { name: 'FUNCTIONS_EXTENSION_VERSION', value: '~4' }
        { name: 'FUNCTIONS_WORKER_RUNTIME', value: 'dotnet-isolated' }
        { name: 'APPINSIGHTS_INSTRUMENTATIONKEY', value: appInsights.properties.InstrumentationKey }
        { name: 'CosmosDb__Endpoint', value: cosmosAccount.properties.documentEndpoint }
        { name: 'ServiceBus__ConnectionString', value: serviceBusNamespace.listKeys().primaryConnectionString }
        { name: 'OpenAI__Endpoint', value: openAIAccount.properties.endpoint }
      ]
    }
  }
}

// ============================================================
// Outputs
// ============================================================
output cosmosEndpoint string = cosmosAccount.properties.documentEndpoint
output serviceBusNamespace string = serviceBusNamespace.name
output searchServiceName string = searchService.name
output storageAccountName string = storageAccount.name
output appInsightsConnectionString string = appInsights.properties.ConnectionString
output containerAppUrl string = containerApp.properties.configuration.ingress.fqdn
output functionAppUrl string = functionApp.properties.defaultHostName
output keyVaultUri string = keyVault.properties.vaultUri
