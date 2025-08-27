using Shared;

namespace UnlockInsert.Processors;

public abstract class Processor
{
  public Processor(string dbPath, Config gameConfig)
  {
    
  }

  public abstract void Process();
}