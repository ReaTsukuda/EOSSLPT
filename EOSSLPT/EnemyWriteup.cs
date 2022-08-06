using System.Text;
using EOSSLPT.EO5GameData;
namespace EOSSLPT;

public class EnemyWriteup
{
  private static readonly string RhematicTemplatePath = "{AssemblyPath}/Resources/EnemyTemplateRhematic.txt";
  private static readonly string BbcodeTemplatePath = "{AssemblyPath}/Resources/EnemyTemplateBbcode.txt";
  private static readonly string SkillTemplatePath = "{AssemblyPath}/Resources/SkillTemplateRhematic.txt";
  private static readonly string AiTemplatePath = "{AssemblyPath}/Resources/AiTemplateRhematic.txt";
  private static readonly string DropTemplatePath = "{AssemblyPath}/Resources/DropTemplateRhematic.txt";
  private static readonly string SpecialTemplatePath = "{AssemblyPath}/Resources/SpecialTemplateRhematic.txt";

  private static readonly string SkillSimpleBasePath = "{Sslpt}/Enemy/SkillSimple";
  private static readonly string SkillCompleteBasePath = "{Sslpt}/Enemy/SkillComplete";
  private static readonly string AiSimpleBasePath = "{Sslpt}/Enemy/AiSimple";
  private static readonly string AiCompleteBasePath = "{Sslpt}/Enemy/AiComplete";

  private static readonly string OneItemUnlock = "Made from (iu){itemQuantity} {item}(/iu).";

  private static readonly string TwoItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source} and (iu){item2Quantity} {item2}(/iu){item2Source}.";

  private static readonly string ThreerItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source}, (iu){item2Quantity} {item2}(/iu){item2Source}, and (iu){item3Quantity} {item3}(/iu){item3Source}.";

  static void ReplaceStandardComponents(EnemyWriteupComponents components, ref string text)
  {
    text = text
      .Replace("{EnemyGraphic}", components.EnemyGraphic)
      .Replace("{Name}", components.Name)
      .Replace("{Level}", components.Data.Level.ToString())
      .Replace("{Hp}", components.Data.Hp.ToString())
      .Replace("{Str}", components.Data.Str.ToString())
      .Replace("{Int}", components.Data.Int.ToString())
      .Replace("{Vit}", components.Data.Vit.ToString())
      .Replace("{Wis}", components.Data.Wis.ToString())
      .Replace("{Agi}", components.Data.Agi.ToString())
      .Replace("{Luc}", components.Data.Luc.ToString())
      .Replace("{Nds}", (components.Data.Luc * 3).ToString())
      .Replace("{Ads}", (components.Data.Int * 2 + components.Data.Luc).ToString())
      .Replace("{Exp}", components.Data.Exp.ToString())
      .Replace("{Cut}", components.Data.Cut.ToString())
      .Replace("{Stab}", components.Data.Stab.ToString())
      .Replace("{Bash}", components.Data.Bash.ToString())
      .Replace("{Fire}", components.Data.Fire.ToString())
      .Replace("{Ice}", components.Data.Ice.ToString())
      .Replace("{Volt}", components.Data.Volt.ToString())
      .Replace("{Blind}", components.Data.Blind.ToString())
      .Replace("{Paralysis}", components.Data.Paralysis.ToString())
      .Replace("{Panic}", components.Data.Panic.ToString())
      .Replace("{Sleep}", components.Data.Sleep.ToString())
      .Replace("{Poison}", components.Data.Poison.ToString())
      .Replace("{Curse}", components.Data.Curse.ToString())
      .Replace("{Stun}", components.Data.Stun.ToString())
      .Replace("{Head}", components.Data.Head.ToString())
      .Replace("{Arm}", components.Data.Arms.ToString())
      .Replace("{Leg}", components.Data.Legs.ToString());
    if (components.Data.LethalResistanceLevel == 0)
    {
      text = text
        .Replace("{Petrify}", $"{components.Data.Petrify}%")
        .Replace("{Death}", $"{components.Data.Death}%");
    }
    else
    {
      text = text
        .Replace("{Petrify}", $"LR {components.Data.LethalResistanceLevel}")
        .Replace("{Death}", $"LR {components.Data.LethalResistanceLevel}");
    }
  }

  static void CheckNameIsValid(string enemyName)
  {
    if (Program.Names.Enemy.Contains(enemyName) == false)
    {
      throw new InvalidDataException($"Unknown enemy: {enemyName}");
    }
  }

  static bool CheckNameIsUnambiguous(string enemyName)
  {
    var numberOfInstances = Program.Names.Enemy.Count(name => name == enemyName);
    return numberOfInstances == 1;
  }

  static bool NeedSpecialSection(EnemyData data, bool dryad, bool starDevourer, bool zombieDragon)
  {
    return data.StartsBattleAsleep
      || data.BindAccumulativeResistanceDisabled
      || data.EndsBattleWhenKilled
      || dryad
      || starDevourer
      || zombieDragon
      || data.Almighty != 100;
  }

  static bool NeedSkillSection(List<string> skillSimpleText, List<string> skillCompleteText)
  {
    return skillSimpleText.Count > 0 || skillCompleteText.Count > 0;
  }

  static bool NeedDropsSection(EnemyWriteupComponents components)
  {
    return components.Data.Drops.Count >= 1;
  }

  static bool NeedAiSection(List<string> aiSimpleText, List<string> aiCompleteText)
  {
    return aiSimpleText.Count > 0 || aiCompleteText.Count > 0;
  }

  #region rhematic-specific code

  public static string GenerateEnemyWriteupRhematic(string enemyName, int updateEnemyIndex, int instanceId = 0)
  {
    // First, check and see if the enemy actually exists.
    CheckNameIsValid(enemyName);
    // Next, get the components. If the name is ambiguous, then we need to do this differently.
    var unambiguousName = CheckNameIsUnambiguous(enemyName);
    // If the name is ambiguous, and an instance number wasn't provided, then error out.
    if (unambiguousName == false && instanceId == 0)
    {
      throw new InvalidOperationException($"Ambiguous enemy name without instance ID: {enemyName}");
    }
    EnemyWriteupComponents components = GetComponents(enemyName, instanceId);
    var buffer = File.ReadAllText(Util.ApplyAssemblyPath(RhematicTemplatePath));
    var skillTemplate = File.ReadAllText(Util.ApplyAssemblyPath(SkillTemplatePath));
    var aiTemplate = File.ReadAllText(Util.ApplyAssemblyPath(AiTemplatePath));
    var dropTemplate = File.ReadAllText(Util.ApplyAssemblyPath(DropTemplatePath));
    var specialTemplate = File.ReadAllText(Util.ApplyAssemblyPath(SpecialTemplatePath));
    var componentName = $"{components.Name}.txt";
    var skillSimplePath = Path.Combine(
      SkillSimpleBasePath.Replace("{Sslpt}", Program.Config.SslptDataRoot),
      componentName);
    var skillCompletePath = Path.Combine(
      SkillCompleteBasePath.Replace("{Sslpt}", Program.Config.SslptDataRoot),
      componentName);
    var aiSimplePath = Path.Combine(
      AiSimpleBasePath.Replace("{Sslpt}", Program.Config.SslptDataRoot),
      componentName);
    var aiCompletePath = Path.Combine(
      AiCompleteBasePath.Replace("{Sslpt}", Program.Config.SslptDataRoot),
      componentName);
    var skillSimple = File.ReadAllLines(skillSimplePath).ToList();
    var skillComplete = File.ReadAllLines(skillCompletePath).ToList();
    var aiSimple = File.ReadAllLines(aiSimplePath).ToList();
    var aiComplete = File.ReadAllLines(aiCompletePath).ToList();
    var isDryad = enemyName.Contains("Dryad");
    var isStarDevourer = enemyName.Contains("Star Devourer");
    var isZombieDragon = false;
    if (NeedSpecialSection(components.Data, isDryad, isStarDevourer, isZombieDragon))
    {
      AddSpecialSectionRhematic(specialTemplate, components.Data, isDryad, isStarDevourer, isZombieDragon, ref buffer);
    }
    else
    {
      buffer = buffer.Replace("{Special}", string.Empty);
    }
    if (NeedSkillSection(skillSimple, skillComplete))
    {
      AddSkillSectionRhematic(skillSimple, skillComplete, skillTemplate, updateEnemyIndex, ref buffer);
    }
    else
    {
      buffer = buffer.Replace("{Skills}", string.Empty);
    }
    if (NeedAiSection(aiSimple, aiComplete))
    {
      AddAiSectionRhematic(aiTemplate, aiSimple, aiComplete, updateEnemyIndex, ref buffer);
    }
    else
    {
      buffer = buffer.Replace("{Ai}", string.Empty);
    }
    if (NeedDropsSection(components))
    {
      AddDropsSectionRhematic(components.Data, dropTemplate, ref buffer);
    }
    else
    {
      buffer = buffer.Replace("{Drops}", string.Empty);
    }
    ReplaceStandardComponents(components, ref buffer);
    return buffer;
  }
  static void AddSpecialSectionRhematic(string template, EnemyData data, bool dryad, bool starDevourer, bool zombieDragon, ref string text)
  {
    var builder = new StringBuilder();
    var result = template;
    if (data.Almighty != 100) { builder.Append($"<li>This enemy has a {data.Almighty}% vulnerability to almighty damage.</li>"); };
    if (data.EndsBattleWhenKilled) { builder.Append("<li>When this enemy is killed, the battle ends, even if other enemies are still alive.</li>"); }
    if (dryad || starDevourer) { builder.Append("<li>This enemy limits the duration of certain disables.</li>"); }
    if (dryad)
    {
      builder.Append("<ul>");
      builder.Append("<li>[DsBlind] Blind: 4 turns</li>");
      builder.Append("<li>[DsParalysis] Paralysis: 4 turns</li>");
      builder.Append("<li>[DsPanic] Panic: 3 turns</li>");
      builder.Append("<li>[DsPetrify] Petrification: 4 turns</li>");
      builder.Append("<li>[DsHead] Head Bind: 4 turns</li>");
      builder.Append("<li>[DsArm] Arm Bind: 4 turns</li>");
      builder.Append("<li>[DsLeg] Leg Bind: 4 turns</li>");
      builder.Append("</ul>");
    }
    else if (starDevourer)
    {
      builder.Append("<ul>");
      builder.Append("<li>[DsBlind] Blind: 4 turns</li>");
      builder.Append("<li>[DsParalysis] Paralysis: 4 turns</li>");
      builder.Append("<li>[DsPetrify] Petrification: 3 turns</li>");
      builder.Append("<li>[DsHead] Head Bind: 3 turns</li>");
      builder.Append("<li>[DsArm] Arm Bind: 3 turns</li>");
      builder.Append("<li>[DsLeg] Leg Bind: 3 turns</li>");
      builder.Append("</ul>");
    }
    result = result.Replace("{Special}", builder.ToString());
    text = text.Replace("{Special}", result);
  }

  static void AddSkillSectionRhematic(List<string> simple, List<string> complete, string template, int updateEnemyIndex, ref string text)
  {
    string result = template;
    var builder = new StringBuilder();
    foreach (var line in simple)
    {
      if (line.Contains("Banshee Dodge") == false)
      {
        builder.Append($"<li>{line}</li>");
      }
    }
    result = result.Replace("{SkillsSimple}", builder.ToString());
    builder.Clear();
    foreach (var line in complete)
    {
      if (line.Contains("Banshee Dodge") == false)
      {
        builder.Append($"<li>{line}</li>");
      }
    }
    result = result.Replace("{SkillsComplete}", builder.ToString());
    result = result.Replace("{EnemyIndex}", updateEnemyIndex.ToString());
    text = text.Replace("{Skills}", result);
  }

  static void AddDropsSectionRhematic(EnemyData data, string dropTemplate, ref string text)
  {
    string result = dropTemplate;
    var builder = new StringBuilder();
    foreach (var drop in data.Drops)
    {
      var dropData = Program.UseItems[drop.UseItemId];
      var chance = $"{drop.Chance}% chance. ";
      var obtained = drop.IsConditional ? $" {drop.DropCondition} " : string.Empty;
      builder.Append($"<li>{dropData.ToString()}: {obtained}{chance} Sells for {dropData.SellPrice} en.</li><ul>");
      var equipItemsMadeFromThis = Util.GetEquipItemIdsMadeFromItem(drop.UseItemId);
      var useItemsMadeFromThis = Util.GetUseItemIdsMadeFromItem(drop.UseItemId);
      if (equipItemsMadeFromThis.Count == 0 && useItemsMadeFromThis.Count == 0)
      {
        builder.Append("<li>Makes nothing.</li>");
      }
      else
      {
        if (equipItemsMadeFromThis.Count > 0)
        {
          foreach (var equipId in equipItemsMadeFromThis)
          {
            var equipData = Program.EquipItems[equipId];
            var unlock = Program.EquipItemUnlock[equipId];
            string madeFrom = String.Empty;
            if (unlock.Items.Count == 1)
            {
              var item = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
              madeFrom = OneItemUnlock
                .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
                .Replace("{item}", item);
            }
            else if (unlock.Items.Count == 2)
            {
              var item1 = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
              var item2 = unlock.Items[1].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[1].Id] : Program.Names.UseItem[unlock.Items[1].Id];
              var item1Source = unlock.Items[0].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[0].Id]}) ";
              var item2Source = unlock.Items[1].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[1].Id]})";
              madeFrom = TwoItemUnlock
                .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
                .Replace("{item1}", item1)
                .Replace("{item1Source}", item1Source)
                .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
                .Replace("{item2}", item2)
                .Replace("{item2Source}", item2Source);
            }
            else if (unlock.Items.Count == 3)
            {
              var item1 = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
              var item2 = unlock.Items[1].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[1].Id] : Program.Names.UseItem[unlock.Items[1].Id];
              var item3 = unlock.Items[2].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[2].Id] : Program.Names.UseItem[unlock.Items[2].Id];
              var item1Source = unlock.Items[0].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[0].Id]}) ";
              var item2Source = unlock.Items[1].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[1].Id]})";
              var item3Source = unlock.Items[2].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[2].Id]})";
              madeFrom = ThreerItemUnlock
                .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
                .Replace("{item1}", item1)
                .Replace("{item1Source}", item1Source)
                .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
                .Replace("{item2}", item2)
                .Replace("{item2Source}", item2Source)
                .Replace("{item3Quantity}", unlock.Items[2].Quantity.ToString())
                .Replace("{item3}", item3)
                .Replace("{item3Source}", item3Source);
            }
            if (equipData.ToString().Contains("Gold] (b)Ancient") == false)
            {
              builder.Append($"<li>{equipData.ToString()}: {madeFrom} Costs {equipData.BuyPrice} en.</li>");
            }
          }
        }
        if (useItemsMadeFromThis.Count > 0)
        {
          foreach (var useId in useItemsMadeFromThis)
          {
            var useData = Program.UseItems[useId + 1];
            var unlock = Program.UseItemUnlock[useId];
            string madeFrom = String.Empty;
            if (unlock.Items.Count == 1)
            {
              var item = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
              madeFrom = OneItemUnlock
                .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
                .Replace("{item}", item);
            }
            else if (unlock.Items.Count == 2)
            {
              var item1 = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
              var item2 = unlock.Items[1].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[1].Id] : Program.Names.UseItem[unlock.Items[1].Id];
              var item1Source = unlock.Items[0].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[0].Id]}) ";
              var item2Source = unlock.Items[1].Id == drop.UseItemId ? string.Empty : $" ({Program.DropSources[unlock.Items[1].Id]})";
              madeFrom = TwoItemUnlock
                .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
                .Replace("{item1}", item1)
                .Replace("{item1Source}", item1Source)
                .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
                .Replace("{item2}", item2)
                .Replace("{item2Source}", item2Source);
            }
            builder.Append($"<li>{useData.ToString()}: {madeFrom} Costs {useData.BuyPrice} en.</li>");
          }
        }
      }
      builder.Append("</ul>");
    }
    result = result.Replace("{Drops}", builder.ToString());
    text = text.Replace("{Drops}", result);
  }

  static void AddAiSectionRhematic(string template, List<string> simple, List<string> complete, int updateEnemyIndex, ref string text)
  {
    var result = template;
    var simpleHtml = GetAiRhematic(simple);
    var completeHtml = GetAiRhematic(complete);
    result = result.Replace("{AiSimple}", simpleHtml);
    result = result.Replace("{AiComplete}", completeHtml);
    result = result.Replace("{EnemyIndex}", updateEnemyIndex.ToString());
    text = text.Replace("{Ai}", result);
  }

  static string GetAiRhematic(List<string> lines)
  {
    var builder = new StringBuilder();
    var currentIndentLevel = 0;
    foreach (var line in lines)
    {
      var lineIndentLevel = GetNumberOfSpacesAtStartOfLine(line);
      if (lineIndentLevel > currentIndentLevel)
      {
        currentIndentLevel = lineIndentLevel;
        builder.Append("<ul>");
      }
      else if (lineIndentLevel < currentIndentLevel)
      {
        while (currentIndentLevel != lineIndentLevel)
        {
          currentIndentLevel -= 2;
          builder.Append("</ul>");
        }
      }
      builder.Append($"<li>{line.Remove(0, currentIndentLevel)}</li>");
    }
    while (currentIndentLevel != 0)
    {
      builder.Append("</ul>");
      currentIndentLevel -= 2;
    }
    return builder.ToString();
  }

  static int GetNumberOfSpacesAtStartOfLine(string line)
  {
    var counter = 0;
    foreach (var character in line)
    {
      if (character == ' ') { counter += 1; }
      else { break; }
    }
    if (counter % 2 == 1)
    {
      throw new InvalidOperationException("Bad indent level in AI writeup.");
    }
    return counter;
  }
  
  #endregion
  
  #region BBcode-specific code
  #endregion

  static EnemyWriteupComponents GetComponents(string enemyName, int instanceId)
  {
    int enemyIndex = 0;
    if (instanceId == 0)
    {
      enemyIndex = Program.Names.Enemy.IndexOf(enemyName);
    }
    else
    {
      for (int instance = 0; instance < instanceId; instance += 1)
      {
        enemyIndex += 1;
        for (int enemyIndexIter = enemyIndex; enemyIndexIter < Program.Enemies.Count; enemyIndexIter += 1)
        {
          if (Program.Names.Enemy[enemyIndexIter] == enemyName)
          {
            enemyIndex = enemyIndexIter;
            break;
          }
        }
      }
    }
    var data = Program.Enemies[enemyIndex];
    var enemyGraphic = Program.EnemyGraphic[enemyIndex];
    return new EnemyWriteupComponents
    {
      Id = enemyIndex,
      Name = enemyName,
      Data = data,
      EnemyGraphic = enemyGraphic
    };
  }

  class EnemyWriteupComponents
  {
    public int Id { get; init; }
    public EnemyData Data { get; init; }
    public string Name { get; init; }
    public string EnemyGraphic { get; init; }
  }
}
