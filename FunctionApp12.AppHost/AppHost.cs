using Projects;

var builder = DistributedApplication.CreateBuilder(args);

var functionapp1 = builder.AddAzureFunctionsProject<Projects.FunctionApp12>("functionapp12");
// Ç±ÇÃ if ï∂ÇÃíÜÇ™ Durable Task Scheduler ÇÃê›íË
if (builder.ExecutionContext.IsRunMode)
{
    var durableTaskScheduler = builder.AddContainer("durable-task-scheduler",
        "mcr.microsoft.com/dts/dts-emulator",
        "latest")
        .WithLifetime(ContainerLifetime.Persistent)
        .WithEndpoint(8080, 8080)
        .WithEndpoint(8082, 8082, scheme: "http", name: "Dashboard");
    var durableTaskSchedulerConnectionString = builder.AddParameter("durable-task-scheduler-connectionstring",
        "Endpoint=http://localhost:8080;Authentication=None");
    functionapp1.WithEnvironment("DURABLE_TASK_SCHEDULER_CONNECTION_STRING", durableTaskSchedulerConnectionString)
        .WithEnvironment("TASKHUB_NAME", "default")
        .WaitFor(durableTaskScheduler);
}

builder.Build().Run();
