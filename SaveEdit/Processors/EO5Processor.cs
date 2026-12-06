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

  private readonly Config GameConfig = gameConfig;

  private static readonly List<S32> LevelThresholds =
  [
    0,
    0,
    100,
    274,
    534,
    895,
    1374,
    1990,
    2765,
    3723,
    4891,
    6298,
    7976,
    9959,
    12285,
    14994,
    18129,
    21737,
    25867,
    30571,
    35905,
    41927,
    48699,
    56286,
    64757,
    74184,
    84642,
    96210,
    108971,
    123011,
    138421,
    155294,
    173728,
    193825,
    215691,
    239435,
    265171,
    293017,
    323095,
    355532,
    390459,
    428011,
    468327,
    511552,
    557834,
    607327,
    660189,
    716583,
    776676,
    840641,
    908656,
    980903,
    1057570,
    1138849,
    1224938,
    1316040,
    1412364,
    1514123,
    1621537,
    1734830,
    1854233,
    1979981,
    2112316,
    2251485,
    2397741,
    2551343,
    2712555,
    2881648,
    3058899,
    3244591,
    3439013,
    3642460,
    3855233,
    4077640,
    4309995,
    4552618,
    4805836,
    5069983,
    5345399,
    5632431,
    5931433,
    6242765,
    6566794,
    6903894,
    7254447,
    7618841,
    7997471,
    8390740,
    8799057,
    9222839,
    9662511,
    10118504,
    10591257,
    11081217,
    11588838,
    12114582,
    12658919,
    13222326,
    13805288,
    14408298,
    99999999
  ];

  private static readonly List<S32> StratumLevelOffsets = [2, 2, 3, 3, 4, 6];

  public override void Save(string saveName, bool catchupExp, S32 stratum, bool maxVitals)
  {
    Directory.CreateDirectory(Path.Combine(GameConfig.SaveArchiveRoot, saveName));
    var saveFiles = Directory.GetFiles(GameConfig.CitraSaveLocation).ToList();
    saveFiles.ForEach(sf => File.Copy(
      sf, 
      Path.Combine(GameConfig.SaveArchiveRoot, saveName, Path.GetFileName(sf)), 
      true));
    Logger.LogInformation($"Copied save files to backup path.");
    WriteSaveYml(Path.Combine(GameConfig.SaveArchiveRoot, saveName), catchupExp, stratum, maxVitals);
    Logger.LogInformation($"Exported save to YAML.");
  }

  private void WriteSaveYml(string savePath, bool adjustExp, S32 stratum, bool maxVitals)
  {
    var save = new SaveEO5(File.ReadAllBytes(Path.Combine(savePath, "m500_game.sav")));
    var ymlModel = new SaveYmlModelEO5(GameConfig, save, maxVitals);
    if (adjustExp)
    {
      Logger.LogInformation($"Applying catchup experience to the exported YAML.");
      ApplyCatchupExp(ymlModel.Characters, stratum);
    }
    var serializer = new SerializerBuilder()
      .WithNamingConvention(PascalCaseNamingConvention.Instance)
      .WithIndentedSequences()
      .Build();
    var yml = serializer.Serialize(ymlModel);
    File.WriteAllText(Path.Combine(savePath, "Save.yml"), yml.Replace("’", "'"));
    File.WriteAllText(Path.Combine(savePath, "SaveOriginal.yml"), yml.Replace("’", "'"));
  }

  private void ApplyCatchupExp(List<CharacterYmlModelEO5> characters, S32 stratum)
  {
    Logger.LogWarning("Stratum is set to S{Stratum}. I hope, for your sake, that this is correct!", stratum);
    var maxLevel = characters.Max(ch => ch.Level);
    var maxExp = characters.Max(ch => ch.Exp);
    var floorLevel = maxLevel - StratumLevelOffsets[stratum - 1] < 1
      ? 1
      : maxLevel - StratumLevelOffsets[stratum - 1];
    var floorExp = LevelThresholds[floorLevel];
    var rng = new Random();
    foreach (var character in characters)
    {
      // Don't apply catchup EXP to the character(s) with the highest EXP in the guild, or to characters who were just
      // in the update (checked by seeing if they have the "in party" flag set).
      if (character.Exp == maxExp)
      {
        Logger.LogInformation("Skipping {Character} for catchup EXP; is at max EXP. (Lv{Level}, {CurrentExp}/{NextExp} EXP)",
          character.Name,
          character.Level,
          character.Exp,
          LevelThresholds.First(lt => lt > character.Exp));
        continue;
      }
      if (character.InParty)
      {
        Logger.LogInformation("Skipping {Character} for catchup EXP; is in the party. (Lv{Level}, {Exp}/{NextExp} EXP)",
          character.Name,
          character.Level,
          character.Exp,
          LevelThresholds.First(lt => lt > character.Exp));
        continue;
      }
      if (character.Exp < floorExp)
      {
        character.Exp = floorExp;
      }
      var expDifference = maxExp - character.Exp;
      var expFactor = Math.Pow(rng.NextDouble(), 1.40f);
      var addedExp = (S32)(expDifference * expFactor);
      character.Exp += addedExp;
      var closestLevelThreshold = LevelThresholds.First(lt => lt > character.Exp);
      var applicableLevel = LevelThresholds.IndexOf(closestLevelThreshold) - 1;
      if (applicableLevel > character.Level)
      {
        var previousLevel = character.Level;
        character.Level = applicableLevel;
        character.AvailableSp += (applicableLevel - previousLevel);
        Logger.LogInformation("{Character} has leveled up from {Before} to {After}. ({Exp}/{NextExp} EXP)", 
          character.Name,
          previousLevel,
          applicableLevel,
          character.Exp,
          LevelThresholds.First(lt => lt > character.Exp));
      }
      else
      {
        Logger.LogInformation("{Character}'s level did not increase. (Lv{Level}, {Exp}/{NextExp} EXP)", 
          character.Name, 
          character.Level,
          character.Exp,
          LevelThresholds.First(lt => lt > character.Exp));
      }
    }
  }

  public override void Restore(string saveName, bool maxVitals)
  {
    // Copying .sav files to the Citra save directory.
    var savePath = Path.Combine(GameConfig.SaveArchiveRoot, saveName);
    var saveFiles = Directory.GetFiles(savePath, "*.sav").ToList();
    saveFiles.ForEach(sf => File.Copy(
      sf, 
      Path.Combine(GameConfig.CitraSaveLocation, Path.GetFileName(sf)), 
      true));
    Logger.LogInformation($"Copied save files to Citra save path.");
    // Loading the save YAML.
    var deserializer = new DeserializerBuilder()
      .WithNamingConvention(PascalCaseNamingConvention.Instance)
      .Build();
    var ymlModel = deserializer.Deserialize<SaveYmlModelEO5>(
      File.ReadAllText(Path.Combine(savePath, "Save.yml")).Replace("'", "’"));
    Logger.LogInformation($"Loaded save YAML.");
    var gameSaveFilePath = Path.Combine(GameConfig.CitraSaveLocation, "m500_game.sav");
    var save = new SaveEO5(File.ReadAllBytes(gameSaveFilePath));
    ymlModel.ApplyToSave(GameConfig, save, maxVitals);
    File.WriteAllBytes(gameSaveFilePath, save.GetModifiedBinaryData());
    Logger.LogInformation($"Wrote modified game save file.");
  }
}