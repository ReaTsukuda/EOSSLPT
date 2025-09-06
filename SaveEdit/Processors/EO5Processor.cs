using LibEtrian.Save.EO5;
using LibEtrian.Text.Types;
using Microsoft.Extensions.Logging;
using SaveEdit.SaveYmlModels;
using SaveEdit.SaveYmlModels.EO5;
using Shared;
using UnlockInsert.Processors;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SaveEdit.Processors;

public class EO5Processor(Config gameConfig) : Processor(gameConfig)
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<EO5Processor>();
  
  private readonly Table EquipItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));

  private readonly Table UseItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));

  private readonly Config GameConfig = gameConfig;

  public override void Save(string saveName)
  {
    Directory.CreateDirectory(Path.Combine(GameConfig.SaveArchiveRoot, saveName));
    var saveFiles = Directory.GetFiles(GameConfig.CitraSaveLocation).ToList();
    saveFiles.ForEach(sf => File.Copy(
      sf, 
      Path.Combine(GameConfig.SaveArchiveRoot, saveName, Path.GetFileName(sf)), 
      true));
    Logger.LogInformation($"Copied save files.");
    WriteSaveYml(Path.Combine(GameConfig.SaveArchiveRoot, saveName));
    Logger.LogInformation($"Exported save to YAML.");
  }

  private void WriteSaveYml(string savePath)
  {
    var save = new SaveEO5(File.ReadAllBytes(Path.Combine(savePath, "m500_game.sav")));
    var ymlModel = new SaveYmlModelEO5(GameConfig, save);
    var serializer = new SerializerBuilder()
      .WithNamingConvention(PascalCaseNamingConvention.Instance)
      .WithIndentedSequences()
      .Build();
    var yml = serializer.Serialize(ymlModel);
    File.WriteAllText(Path.Combine(savePath, "Save.yml"), yml);
  }

  public override void Restore(string saveName)
  {
  }
}