using Barc.Cli;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

return await BarcCli.RunAsync(args, Console.Out, Console.Error, Environment.CurrentDirectory, cancellationToken: cancellation.Token);
