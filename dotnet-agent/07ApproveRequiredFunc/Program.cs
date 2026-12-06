using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

//1定义敏感的企业工具

public static class FinanceTools
{
    [Description("**向客户办理财务退款。仅在用户明确提出退款要求并提供订单 ID 时使用此操作。**")]
    public static string IssueRefund(
        [Description("The Order ID to refund (e.g., ORD-12345).")] string orderId,
        [Description("The decimal amount to refund.")] decimal amount)
    {
        // Simulating a deterministic call to a payment gateway (e.g., Stripe or PayPal)
        Console.WriteLine($"\n[SYSTEM LOG] Executing secure transaction: Refunded ${amount} to {orderId}.\n");
        return $"SUCCESS: ${amount} has been refunded to order {orderId}.";
    }
}

class Program
{
    static async Task Main(string[] args)
    {
        //1 建立链接参数
        var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? throw new InvalidOperationException("AZURE_OPENAI_ENDPOINT is not set.");
        var deploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? "gpt-5-mini";


        // 2 创建一个工具工厂，用于创建工具对象
        AIFunction rawRefundFunction = AIFunctionFactory.Create(FinanceTools.IssueRefund);
        // 3 创建一个工具对象，用于包装原始工具对象，并添加一个提示，提示要求用户确认退款 （人机协同）
        AIFunction secureRefundTool = new ApprovalRequiredAIFunction(rawRefundFunction);


       

        // 4创建通用聊天客户端对象，使用AsIChatClient()方法将Azure OpenAI客户端转换为IChatClient接口
        IChatClient chatClient = new AzureOpenAIClient(
                new Uri(endpoint),
                new AzureCliCredential())
            .GetChatClient(deploymentName)
            .AsIChatClient();


        //5 构建智能体,只要两个参数：一个是聊天客户端，一个是提示，提示就企业指令
        AIAgent agent = chatClient.AsAIAgent(
            name: "FinanceSupport",
            instructions: "**你是一名拥有账单 / 退款权限的客服专员，必须协助用户办理退款**",
            tools: [secureRefundTool]
          );


        //6 新增记忆容器
        AgentSession session = await agent.CreateSessionAsync();

        Console.WriteLine($"Agent '{agent.Name}' initialized. Ready for secure requests.\n");


        string prompt = "我为同一个订单ORD-000999 支付2次，请帮我解决一次退款$45.5.";
      
        Console.WriteLine($"User: {prompt}");
        // 执行智能体
        AgentResponse response = await agent.RunAsync(prompt,session);
        // 7. 从本轮 Agent 的响应里，把所有“等待人工审批的工具调用请求”筛选出来，放进一个列表，供后面判断是否暂停并询问用户
        var approvalRequests = response.Messages
            .SelectMany(x => x.Contents)
            .OfType<ToolApprovalRequestContent>()
            .ToList();

        if (approvalRequests.Any())
        {
            ToolApprovalRequestContent request = approvalRequests.First();

            var requestToolCall = (FunctionCallContent)request.ToolCall;
            string toolName = requestToolCall.Name;
            string toolArguments = JsonSerializer.Serialize(requestToolCall.Arguments);

            // Display the AI's intent to the human manager
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"\n[SECURITY ALERT] Agent requests permission to execute '{toolName}'");
            Console.WriteLine($"Proposed Arguments: {toolArguments}");
            Console.Write("Do you approve this action? [Y/N]: ");
            Console.ResetColor();

            string? input = Console.ReadLine();
            bool isApproved = input?.Trim().ToUpper() == "Y";

            // 8. 将人类的决定发送回智能体，以继续执行
            var approvalMessage = new ChatMessage(
                ChatRole.User,
                new[] { request.CreateResponse(isApproved) }
            );

            response = await agent.RunAsync(approvalMessage, session);
        }

        // 7. Print the final synthesis
        Console.WriteLine($"\nAgent: {response.Text}");

    }
}


