
// 1. Define the variables we extracted from Microsoft Foundry
using System.Diagnostics.Metrics;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI.Chat;


/*
 * 采用Azure OpenAI 作为智能体
 * 需要设置环境变量：
 */
var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? throw new InvalidOperationException("AZURE_OPENAI_ENDPOINT is not set.");
var deploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? "gpt-5-mini";

// 2. 创建智能体
AIAgent agent = new AzureOpenAIClient(
        // 终结点
        new Uri(endpoint),
        //请求从MicrosoftEntra ID 获取一个安全令牌        
        new AzureCliCredential())
    .GetChatClient(deploymentName)
    .AsAIAgent(instructions:"你是一个助手，回答要简洁");

// 3. Define the Agent's Anatomy
Console.WriteLine(await agent.RunAsync("中国面积最小的城市是哪里"));