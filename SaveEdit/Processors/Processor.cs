using Shared;

namespace UnlockInsert.Processors;

public abstract class Processor
{
  public Processor(Config gameConfig)
  {
    
  }

  public abstract void Save(string saveName);

  public abstract void Restore(string saveName);
}