using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RealmPortal.Contracts;
using RealmPortal.Dummy;
using RealmPortal.Native;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Security;

namespace RealmPortal.Functions;

public sealed class PortalEngineHost
{
    private readonly IConfiguration configuration;private readonly SemaphoreSlim gate=new(1,1);private IPortalBackend? engine;
    public string Mode {get;}
    public InstallationSettings Installation {get;}
    public NativeOptions Native {get;private set;}=new();
    public PortalDataOptions Data {get;private set;}=new();
    public ISecurityStore Store {get;}
    public IGameSecurityStore Accounts {get;}
    public AccountSecurityService Security {get;}
    public IPortalProfiles Profiles {get;}
    public SetupCoordinator Setup {get;}
    public PortalEngineHost(IConfiguration configuration)
    {
        this.configuration=configuration;Mode=configuration["Portal:Mode"]??"Dummy";if(Mode is not ("Native" or "Dummy"))throw new InvalidOperationException("Unknown portal backend mode.");
        Installation=new(configuration["Security:StatePath"]??Path.Combine(AppContext.BaseDirectory,"portal-security"));Reload();
        if(Mode=="Native"){Store=new MySqlSecurityStore(()=>Data,Installation.Protector);Accounts=new MySqlGameSecurityStore(()=>Native,()=>configuration.GetSection("Security:TechnicalAccounts").Get<string[]>()??[]);}
        else{Store=new MemorySecurityStore();var accounts=new MemoryGameSecurityStore();accounts.Seed(101,"TESTACCOUNT","DemoPass123!");accounts.Seed(102,"FAMILYTEST","DemoPass123!");accounts.Seed(9001,"SERVERADMIN","DemoPass123!",true);Accounts=accounts;}
        Security=new(Store,Accounts,TimeProvider.System,Native.PortalTitle,new MailTransport(new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(45)}));
        Profiles=new AccountProfileService(Accounts,Mode=="Native"?new MySqlAccountProfileStore(()=>Data):new MemoryAccountProfileStore());
        Setup=new(Installation,()=>Native,()=>Data,Store,Accounts,Security,TimeProvider.System,Mode,Reload);
    }
    public void Reload()
    {
        var saved=Installation.Read();var native=new NativeOptions();configuration.GetSection("Native").Bind(native);configuration.GetSection("Sessions").Bind(native.Sessions);var data=new PortalDataOptions();configuration.GetSection("PortalData").Bind(data);
        if(saved.Native is {} n)
        {
            if(string.IsNullOrEmpty(native.ConnectionString))native.ConnectionString=n.ConnectionString;
            if(configuration["Native:AuthDatabase"] is null)native.AuthDatabase=n.AuthDatabase;
            if(configuration["Native:AuthDomainId"] is null)native.AuthDomainId=n.AuthDomainId;
            if(string.IsNullOrEmpty(native.SecretsKey))native.SecretsKey=n.SecretsKey;
            if(string.IsNullOrEmpty(native.TotpMasterSecret))native.TotpMasterSecret=n.TotpMasterSecret;
            if(native.Realms.Length==0)native.Realms=n.Realms;
            if(configuration["Native:PortalTitle"] is null)native.PortalTitle=n.PortalTitle;
        }
        if(saved.Data is {} d&&string.IsNullOrEmpty(data.ConnectionString)){data.ConnectionString=d.ConnectionString;data.ServerVersion=d.ServerVersion;data.Provider=d.Provider;}
        Native=native;Data=data;engine=null;
    }
    public async Task<IPortalBackend> GetEngineAsync(CancellationToken token=default)
    {
        if(engine is {} existing)return existing;await gate.WaitAsync(token);
        try
        {
            if(engine is not null)return engine;if(Mode=="Dummy")return engine=new DummyEngine();
            try{Native.Validate();Data.Validate(Native);}catch(InvalidOperationException){throw new DemoException("A portál beállítása még nem teljes. Az üzemeltető folytathatja a beállítást.",503);}
            if(Data.Provider!="MySql")throw new DemoException("A biztonsági funkciókhoz saját MySQL-adatbázis szükséges.",503);
            var documents=new MySqlPortalDocumentStore(Native,Data);
            try{await documents.InitializeAsync(token);}
            catch(InvalidOperationException){throw new DemoException("A portál beállítása még nem teljes. Az üzemeltető folytathatja a beállítást.",503);}
            var paymentOptions=new RealmPortal.Native.Payments.PaymentOptions();configuration.GetSection("Payments").Bind(paymentOptions);
            engine=new NativeBackend(Native,store:documents,payments:new RealmPortal.Native.Payments.MySqlPaymentRepository(Data),gateways:new RealmPortal.Native.Payments.PaymentGatewayFactory(new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(40)}),paymentOptions:paymentOptions,security:Security,data:Data);
            return engine;
        }
        finally{gate.Release();}
    }
}
public sealed class PortalMailWorker(PortalEngineHost host,ILogger<PortalMailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try{if(!await host.Security.DispatchOneAsync(stoppingToken))await Task.Delay(TimeSpan.FromSeconds(5),stoppingToken);}
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception e)when(e is MySqlConnector.MySqlException or Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException or ArgumentException or System.Security.Cryptography.CryptographicException)
            {logger.LogWarning("Mail dispatcher is waiting for a usable portal database or configuration ({ErrorType}).",e.GetType().Name);await Task.Delay(TimeSpan.FromSeconds(15),stoppingToken);}
        }
    }
}
