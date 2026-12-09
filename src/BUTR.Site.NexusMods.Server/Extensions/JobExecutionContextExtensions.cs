using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Server.Utils.Quartz;

using Quartz;

using System;
using System.Globalization;

namespace BUTR.Site.NexusMods.Server.Extensions;

internal static class JobExecutionContextExtensions
{
    extension(IJobExecutionContext context)
    {
        public IJobExecutionContext SetReturnCode(string value)
        {
            context.Put(JobDataMapKeys.ReturnCode, value);
            return context;
        }

        public IJobExecutionContext SetReturnCode(int value)
        {
            context.Put(JobDataMapKeys.ReturnCode, value.ToString());
            return context;
        }

        public IJobExecutionContext SetExecutionDetails(string execDetails)
        {
            context.Put(JobDataMapKeys.ExecutionDetails, execDetails);
            return context;
        }

        public IJobExecutionContext SetIsSuccess(bool success)
        {
            context.Put(JobDataMapKeys.IsSuccess, success);
            return context;
        }

        /// <summary>
        /// Marks the run as failed when <paramref name="result"/> is a failure. Returns true when the job should stop.
        /// </summary>
        public bool TrySetFailure<T>(Result<T> result, string operation)
        {
            if (result.IsSuccess)
                return false;

            context.Result = $"{operation} failed: {result.Error.Message}";
            context.SetIsSuccess(false);
            return true;
        }

        public string? GetReturnCode()
        {
            var val = context.Get(JobDataMapKeys.ReturnCode);
            return val != null ? Convert.ToString(val, CultureInfo.InvariantCulture) : null;
        }

        public string? GetExecutionDetails()
        {
            var val = context.Get(JobDataMapKeys.ExecutionDetails);
            return val != null ? Convert.ToString(val, CultureInfo.InvariantCulture) : null;
        }

        public bool? GetIsSuccess()
        {
            var val = context.Get(JobDataMapKeys.IsSuccess);
            return val == null ? null : Convert.ToBoolean(val);
        }
    }
}