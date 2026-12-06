
using System.ComponentModel;
using System.Text.Json.Serialization;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;


[Description("此方法检索企业物流订单的当前运输状态,只有在用户明确提供订单ID时才能调用此方法")]
public static class LogisticsTools
{
    public static string GetOrderStatus(
        [Description("区分大小写的字母数字订单，表示符格式必须从ORD-开始，后面5个数字 ")] string orderId)
    {
        
        if (orderId=="ORD-12345") return "已发货";
        if (orderId == "ORD-999999") return "PENDING-Awaiting Stock Validation";
        return "不确定状态";

    }   
}

class Program
{
   static async Task  Main(string[] args)
    {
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
        AIAgent agent = chatClient.AsAIAgent(
            name: "LogisticsSupport", 
            instructions: "你是一个客户服务智能体，帮助我们准确的跟踪他们的订单",
            tools: [AIFunctionFactory.Create(LogisticsTools.GetOrderStatus)]            
          );

        Console.WriteLine($"Agent '{agent.Name}' initialized .Ready to assist.\n");

        //4 执行智能体的AGENT的 RunAsync()方法，传入一个字符串，返回一个AgentResponse对象，包含了智能体的回答和元信息
        Console.WriteLine("---------同步执行-------------");
        string prompt = "请帮我查询订单ORD-12345的当前状态";
       
        Console.WriteLine($"User: {prompt}");
        AgentResponse response=await agent.RunAsync(prompt);
        Console.WriteLine($"Agent:{response.Text}");



        //5 streaming执行智能体
        Console.WriteLine("---------流式执行-------------");
        await agent.RunAsync("ORD-12345");

        string prompt2 = "请帮我查询订单ORD-99999的当前状态";
        Console.WriteLine($"User: {prompt2}");
        Console.WriteLine("Agent: ");

        await foreach (AgentResponseUpdate update in agent.RunStreamingAsync(prompt2))
        {
            Console.Write(update.Text);
        }
        Console.WriteLine("\n");


    }
}

