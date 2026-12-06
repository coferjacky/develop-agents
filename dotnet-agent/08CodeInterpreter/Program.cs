using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI.Graders;
using OpenAI.Responses;


//6_27
//1 建立链接参数
var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? throw new InvalidOperationException("AZURE_OPENAI_ENDPOINT is not set.");
var deploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? "gpt-5-mini";


//2 创建AI工具列表，第一部分 代码解释器
List<AITool> tools = [];
#pragma warning disable OPENAI001
//添加代码解释器工具
tools.Add(ResponseTool.CreateCodeInterpreterTool(new CodeInterpreterToolContainer(CodeInterpreterToolContainerConfiguration.CreateAutomaticContainerConfiguration())));
#pragma warning restore OPENAI001

// 3创建通用聊天客户端对象，使用AsIChatClient()方法将Azure OpenAI客户端转换为IChatClient接口
IChatClient chatClient = new AzureOpenAIClient(
        new Uri(endpoint),
        new AzureCliCredential())
    .GetChatClient(deploymentName)
    .AsIChatClient();



//4 构建智能体,只要两个参数：一个是聊天客户端，一个是提示，提示就企业指令，一个是工具列表
AIAgent mathAgent = chatClient.AsAIAgent(name: "DataAnalyst", instructions: "你是数据分析师，你必须写出并执行Python代码回答复杂数学和数据问题和数据分析，别去猜测答案", tools: tools);


Console.WriteLine($"Agent '{mathAgent.Name}' is online with and GraderPython sandbox.\n");
string prompt = "计算第10个斐波拉契数并确定它是否为质素";


Console.WriteLine($"User:{prompt}");
//4 执行智能体
AgentResponse response=await mathAgent.RunAsync(prompt);
Console.WriteLine($"Agent :{response.Text}");




//// File Search Tool
//// In a real scenario, this ID is retrieved from your Azure AI Foundry project
//string corporateVectorStoreId = "vs-987654321";

//// Initialize the Agent with the File Search capability pointing to your data
//AIAgent financeAgent = new AzureOpenAIClient(new Uri(endpoint), new AzureCliCredential())
//    .GetChatClient(deploymentName)
//    .AsAIAgent(
//        name: "FinancialAnalyst",
//        instructions: "You are a financial analyst. Answer questions strictly based on the provided corporate documents...",
//        tools: [new FileSearchToolDefinition(vectorStoreIds: [corporateVectorStoreId])]
//    );

//string prompt = "What were the key risk factors in the Q3 Report?";

//// Web Search tool
//// Initialize the Agent with live internet access
//AIAgent researchAgent = new AzureOpenAIClient(new Uri(endpoint), new AzureCliCredential())
//    .GetChatClient(deploymentName)
//    .AsAIAgent(
//        name: "MarketResearcher",
//        instructions: "You are a market researcher. Always verify current events using the Web Search tool before providing an answer. Cite your sources.",
//        tools: [new WebSearchToolDefinition()]
//    );

//string prompt = "What were the yesterday's major tech announcements";