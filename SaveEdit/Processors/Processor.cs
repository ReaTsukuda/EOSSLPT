using Shared;

namespace UnlockInsert.Processors;

public abstract class Processor
{
  public Processor(Config gameConfig)
  {
    
  }

  public abstract void Save(string saveName, bool catchupExp, S32 stratum, bool maxVitals);

  public abstract void Restore(string saveName, bool maxVitals);
}