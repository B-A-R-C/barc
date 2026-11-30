using Barc.Core.Domain;
using Barc.Core.Tasks;
using Barc.Persistence.Sqlite;

// Usage: CrashHelper <database path> <task guid>
var store = SqliteStateStore.Open(args[0]);
var transaction = await store.BeginAsync();
var task = new EngineeringTask(new TaskId(Guid.Parse(args[1])), "written by a process that crashes", TaskOrigin.FromDefinition("crash-test"), RiskLevel.Low);
task.TransitionTo(TaskState.Evaluated, new Actor(ActorKind.System, "crash-helper"), "scored", DateTimeOffset.UnixEpoch);
await transaction.Tasks.SaveAsync(task, 0);
await transaction.Values.SetAsync("crash", "key", "value");
Console.Out.WriteLine("written");
Console.Out.Flush();
Environment.FailFast("Simulated crash before commit.");
