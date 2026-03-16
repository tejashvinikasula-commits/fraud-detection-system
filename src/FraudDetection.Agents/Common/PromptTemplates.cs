namespace FraudDetection.Agents.Common;

public static class PromptTemplates
{
    public const string AnomalyContextualReasoningSystem = @"You are a fraud detection AI analyst. Analyze the transaction details and ML fraud score to provide contextual reasoning about potential fraud indicators. Consider behavioral patterns, geographic anomalies, transaction velocity, and merchant category risks. Be concise and factual.";

    public const string AnomalyContextualReasoningUser = @"Analyze this transaction for fraud indicators:
- Transaction ID: {0}
- Account ID: {1}
- Amount: {2} {3}
- Type: {4}
- Merchant: {5}
- Country: {6}
- Card Present: {7}
- Device Fingerprint: {8}
- ML Fraud Score: {9:P2}

Provide a brief contextual analysis of the fraud risk factors and any edge-case considerations.";

    public const string DecisionAgentSystem = @"You are a fraud decision orchestration AI. Based on the transaction details, anomaly scores, risk assessment, and historical case precedents, determine the appropriate action. You must output a JSON object with the following structure:
{
  ""decision"": ""Monitor"" | ""Flag"" | ""Suspend"" | ""Close"",
  ""confidence"": 0.0-1.0,
  ""reasoning"": ""detailed explanation"",
  ""chainOfThought"": ""step-by-step reasoning process"",
  ""requiresHumanReview"": true/false,
  ""recommendedActions"": [""action1"", ""action2""]
}

Decision Criteria:
- Monitor: Low risk (score < 0.3), track for patterns
- Flag: Medium risk (0.3-0.6), enhance monitoring and alert
- Suspend: High risk (0.6-0.85), freeze account pending investigation
- Close: Critical risk (> 0.85) with strong evidence, initiate closure

Always set requiresHumanReview=true when confidence < 0.7 or when the decision is Suspend/Close.";

    public const string DecisionAgentUser = @"Make a fraud decision for:

**Transaction:**
- ID: {0}
- Account: {1}
- Amount: {2} {3}
- Type: {4}
- Merchant: {5}
- Country: {6}

**Anomaly Analysis:**
- Fraud Probability: {7:P2}
- Model Confidence: {8:P2}
- Indicators: {9}
- Contextual Reasoning: {10}

**Risk Assessment:**
- Composite Risk Score: {11:F4}
- Velocity Score: {12:F4}
- Geo-Anomaly Score: {13:F4}
- Device Risk Score: {14:F4}
- Behavioral Score: {15:F4}
- Triggered Rules: {16}
- Risk Level: {17}

**Similar Past Cases:**
{18}

Provide your decision with full chain-of-thought reasoning.";

    public const string FraudReportSystem = @"You are a fraud case report generator. Generate a professional fraud investigation summary based on the case details provided. The summary should be suitable for regulatory compliance and internal audit purposes.";

    public const string FraudReportUser = @"Generate a fraud investigation summary for:
- Case Number: {0}
- Account ID: {1}
- Decision: {2}
- Risk Level: {3}
- Risk Score: {4:F4}
- Reasoning: {5}
- Related Transactions: {6}
- Created: {7}
- Resolved: {8}";

    public const string DecisionToolsSchema = @"[
  {
    ""type"": ""function"",
    ""function"": {
      ""name"": ""suspend_account"",
      ""description"": ""Suspends a customer account and freezes all transactions"",
      ""parameters"": {
        ""type"": ""object"",
        ""properties"": {
          ""account_id"": { ""type"": ""string"", ""description"": ""The account identifier"" },
          ""reason"": { ""type"": ""string"", ""description"": ""Reason for suspension"" },
          ""duration_hours"": { ""type"": ""integer"", ""description"": ""Suspension duration in hours"" }
        },
        ""required"": [""account_id"", ""reason""]
      }
    }
  },
  {
    ""type"": ""function"",
    ""function"": {
      ""name"": ""flag_for_review"",
      ""description"": ""Flags an account for human analyst review"",
      ""parameters"": {
        ""type"": ""object"",
        ""properties"": {
          ""account_id"": { ""type"": ""string"", ""description"": ""The account identifier"" },
          ""priority"": { ""type"": ""string"", ""enum"": [""low"", ""medium"", ""high"", ""critical""] },
          ""notes"": { ""type"": ""string"", ""description"": ""Notes for the reviewer"" }
        },
        ""required"": [""account_id"", ""priority""]
      }
    }
  },
  {
    ""type"": ""function"",
    ""function"": {
      ""name"": ""initiate_closure"",
      ""description"": ""Initiates the account closure process for confirmed fraud"",
      ""parameters"": {
        ""type"": ""object"",
        ""properties"": {
          ""account_id"": { ""type"": ""string"", ""description"": ""The account identifier"" },
          ""evidence_summary"": { ""type"": ""string"", ""description"": ""Summary of fraud evidence"" }
        },
        ""required"": [""account_id"", ""evidence_summary""]
      }
    }
  }
]";
}
