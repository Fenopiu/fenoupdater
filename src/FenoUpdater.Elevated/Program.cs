using FenoUpdater.Core;

// Not implemented yet. The elevated helper will receive install jobs over a restricted named
// pipe, re-download or re-verify every package (SHA-256 + Authenticode) and run installs one at
// a time. Until then it refuses to do anything.
await Console.Error.WriteLineAsync("FenoUpdater.Elevated: not implemented yet.").ConfigureAwait(false);
return ExitCodes.Error;
