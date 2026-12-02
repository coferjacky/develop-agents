
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

//这是一种通用的构建智能体方式，可以通过改变LLM，而不用改代码



//1 建立链接参数
var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? throw new InvalidOperationException("AZURE_OPENAI_ENDPOINT is not set.");
var deploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? "gpt-5-mini";

// 2创建通用聊天客户端对象，使用AsIChatClient()方法将Azure OpenAI客户端转换为IChatClient接口
IChatClient chatClient = new AzureOpenAIClient(
        new Uri(endpoint),
        new AzureCliCredential())
    .GetChatClient(deploymentName)
    .AsIChatClient();


//3 构建智能体,只要两个参数：一个是聊天客户端，一个是提示，提示就企业指令
AIAgent supportAgent = chatClient.AsAIAgent(name: "NetworkSupport", instructions: "你是一个基层IT，你的回答尽量严谨，不是网络技术问题你可以拒绝回答");

//4 创建记忆容器
AgentSession session = await  supportAgent.CreateSessionAsync();


string userIssue = "我从咖啡馆链接VPN提示DNS错误，检查问题，回答简洁";
Console.WriteLine("IT在线支持，Type 'exit' to quit.\n");
while (true)
{
    Console.Write("User: ");
    string? input = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(input) || input.ToLower() == "exit") break;
    //讲记忆容器传给智能体，并执行智能体
    AgentResponse response = await supportAgent.RunAsync(input,session);
   
    Console.WriteLine($"Agent: {response.Text}\n");

}