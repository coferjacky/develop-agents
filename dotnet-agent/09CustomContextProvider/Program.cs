using System.Text;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI.Chat;
using OpenAI.Responses;

//开发自定义上下文程序：做一个“员工信息收集 + 动态改写规则 + 跨会话记住信息”的内部助手\
//每次问 AI 前先看档案拼提示（ProvideAIContextAsync） → 每次聊完后看能不能顺手把新信息抽出来存进档案（StoreAIContextAsync）
//→ 关掉重开时靠序列化/反序列化把档案带走（SerializeSessionAsync / DeserializeSessionAsync）。

//第一步 定义强类型状态对象 ：存放当前会话里认识的员工信息：姓名（EmployeeName）和部门（Department）。

internal sealed class EmployeeProfile
{
    public string? EmployeeName { get; set; }
    public string? Department { get; set; }
}

// 第二步 自定义上下文提供者 从AI上下文提供程序继承的员工配置文件提供程序
internal sealed class EmployeeProfileProvider : AIContextProvider
{
    // 创建一个新的会话状态
    private readonly ProviderSessionState<EmployeeProfile> _sessionState;
    // 创建一个聊天客户端
    private readonly IChatClient _chatClient;

    public EmployeeProfileProvider(IChatClient chatClient) : base(null, null)
    {
        //如果某个会话第一次用，就自动建一个空的 EmployeeProfile；this.GetType().Name 相当于给这份数据贴上 "EmployeeProfileProvider" 的标签，方便以后序列化/反序列化时对号入座
        _sessionState = new ProviderSessionState<EmployeeProfile>(
            _ => new EmployeeProfile(),
            this.GetType().Name);
        //聊天客户端
        _chatClient = chatClient;
    }

    public override IReadOnlyList<string> StateKeys => [_sessionState.StateKey];
   

    public EmployeeProfile GetProfile(AgentSession session) => _sessionState.GetOrInitializeState(session);

    // 发问前，根据“已知信息”动态拼指令
    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default)
    {
        var profile = _sessionState.GetOrInitializeState(context.Session);
        StringBuilder instructions = new();

        // 根据当前已知状态动态构建指令
        instructions
            .AppendLine(profile.EmployeeName is null ?
                "请向用户询问其姓名，在用户提供姓名之前，礼貌地拒绝回答公司相关问题." :
                $"用户名字是 {profile.EmployeeName}.")
            .AppendLine(profile.Department is null ?
                "请向用户询问其所在部门（例如 HR、IT、财务），在用户提供部门之前，礼貌地拒绝回答公司相关问题" :
                $"用户部门是 {profile.Department}. 请让你的回答贴合该部门的情况.");

        return new ValueTask<AIContext>(new AIContext { Instructions = instructions.ToString() });
    }

    // 聊完后，顺手从用户发言里提取并保存信息
    protected override async ValueTask StoreAIContextAsync(InvokedContext context, CancellationToken cancellationToken = default)
    {
        var profile = _sessionState.GetOrInitializeState(context.Session);

        // If we are missing data, run a lightweight background LLM extraction on the user's messages
        if ((profile.EmployeeName is null || profile.Department is null) && context.RequestMessages.Any(x => x.Role == ChatRole.User))
        {
            var result = await _chatClient.GetResponseAsync<EmployeeProfile>(
                context.RequestMessages,
                new ChatOptions() { Instructions = "Extract the user's name and corporate department from the message if present. If not present, return nulls." },
                cancellationToken: cancellationToken);

            // Update state with extracted data
            profile.EmployeeName ??= result.Result?.EmployeeName;
            profile.Department ??= result.Result?.Department;
        }

        // Save the updated state back to the session
        _sessionState.SaveState(context.Session, profile);
    }
}



class Program
{
    static async Task Main(string[] args)
    {
        var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? throw new InvalidOperationException("AZURE_OPENAI_ENDPOINT is not set.");
        var deploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? "gpt-5-mini";

        ChatClient chatClient = new AzureOpenAIClient(new Uri(endpoint), new AzureCliCredential())
            .GetChatClient(deploymentName);

        // 3. Initialize the Agent with our custom stateful provider
        AIAgent agent = chatClient.AsAIAgent(new ChatClientAgentOptions()
        {
            //agent名字
            Name = "CorporateGuide",
            //agent描述
            Description = "这是一个内部企业助手，可以帮助你了解公司远程工作政策，以及提供部门相关信息。",
            //聊天配置i
            ChatOptions = new() { Instructions = "你是一个和蔼的内部企业助手" },
            AIContextProviders = [new EmployeeProfileProvider(chatClient.AsIChatClient())]
        });

        // 4. 建立一个新会话
        AgentSession session = await agent.CreateSessionAsync();

        Console.WriteLine("--- 开始一个新会话 ---");
        //此时姓名和部门都还是 null,ProvideAIContextAsync 注入的指令会让 AI 礼貌要求先提供姓名和部门
        Console.WriteLine(await agent.RunAsync("公司关于远程工作政策是什么?", session));
        //AI 回答后，StoreAIContextAsync 在后台抽取出 EmployeeName = "JACKY"、Department = "IT" 并存进 session。
        Console.WriteLine(await agent.RunAsync("我名字是JACKY，我在IT部门工作.", session));

        // 5. 把会话状态（包括提取出来的 EmployeeProfile）转成 JsonElement。
        JsonElement serializedSession = await agent.SerializeSessionAsync(session);

        Console.WriteLine("\n--- 模拟新的一天 ---");

        // 6. 从这份 JSON 恢复出新会话对象 resumedSession。
        var resumedSession = await agent.DeserializeSessionAsync(serializedSession);

        Console.WriteLine(await agent.RunAsync("你能提醒我，我的部门吗?", resumedSession));

        // 7. Accessing the strongly-typed memory directly from code
        var profileProvider = agent.GetService<EmployeeProfileProvider>();
        var profile = profileProvider?.GetProfile(resumedSession);

        Console.WriteLine("\n[SYSTEM DIAGNOSTICS] Explicitly reading memory component:");
        Console.WriteLine($"Extracted Name: {profile?.EmployeeName}");
        Console.WriteLine($"Extracted Department: {profile?.Department}");

    }
}