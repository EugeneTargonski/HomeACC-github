using HomeACC.Models;
using System.Collections.Concurrent;

namespace HomeACC.Services;

public interface IImportJobTracker
{
    ImportJob CreateJob(int accountId, string fileName);
    ImportJob? GetJob(string jobId);
    void UpdateProgress(string jobId, int processedChunks, int transactionsFound);
    void CompleteJob(string jobId, ImportResult result);
    void FailJob(string jobId, string error);
}

public class ImportJobTracker : IImportJobTracker
{
    private readonly ConcurrentDictionary<string, ImportJob> _jobs = new();

    public ImportJob CreateJob(int accountId, string fileName)
    {
        var job = new ImportJob
        {
            AccountId = accountId,
            FileName = fileName,
            Status = ImportJobStatus.Processing
        };
        _jobs[job.Id] = job;
        return job;
    }

    public ImportJob? GetJob(string jobId)
    {
        _jobs.TryGetValue(jobId, out var job);
        return job;
    }

    public void UpdateProgress(string jobId, int processedChunks, int transactionsFound)
    {
        if (_jobs.TryGetValue(jobId, out var job))
        {
            job.ProcessedChunks = processedChunks;
            job.TransactionsFound = transactionsFound;
        }
    }

    public void CompleteJob(string jobId, ImportResult result)
    {
        if (_jobs.TryGetValue(jobId, out var job))
        {
            job.Status = ImportJobStatus.Completed;
            job.Result = result;
            job.CompletedAt = DateTime.UtcNow;
        }
    }

    public void FailJob(string jobId, string error)
    {
        if (_jobs.TryGetValue(jobId, out var job))
        {
            job.Status = ImportJobStatus.Failed;
            job.Errors.Add(error);
            job.CompletedAt = DateTime.UtcNow;
        }
    }
}