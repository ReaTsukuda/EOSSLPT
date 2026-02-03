using Microsoft.Extensions.Logging;
using Shared.ConfigObjects;

namespace PartyRand;

public class PartyRandomizer(List<PlayerCharacter> playerCharacters)
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger("PartyRand.Program");
  private static Random Rng = new();
  
  private List<PlayerCharacter> PlayerCharacters { get; init; } = playerCharacters;
  
  /// <summary>
  /// The current pool of valid characters.
  /// </summary>
  private Dictionary<PlayerCharacter, int> ValidCharacters;

  /// <summary>
  /// The weight assigned to a character when they are mandatory.
  /// </summary>
  private const int MandatoryWeight = 999999;
  
  /// <summary>
  /// The weight adjustment for characters whose mandatory row no longer has any room.
  /// </summary>
  private const int NoRoomWeightAdjustment = -999999;

  /// <summary>
  /// The weight adjustment for characters tagged with DisablesEvasion when the current party has any characters
  /// tagged with LowAccuracy.
  /// </summary>
  private const int DisablesEvasionSynergyWeightAdjustment = 10;

  /// <summary>
  /// The weight adjustment for characters tagged with LowAccuracy when the current party has any characters
  /// tagged with DisablesEvasion.
  /// </summary>
  private const int LowAccuracySynergyWeightAdjustment = 5;

  /// <summary>
  /// The weight adjustment for characters tagged with CoreDefense when the current party has any other characters
  /// tagged with CoreDefense.
  /// </summary>
  private const int CoreDefenseOverlapWeightAdjustment = -5;

  /// <summary>
  /// The weight adjustment for characters tagged with Summons when the current party has any other characters
  /// tagged with Summons.
  /// </summary>
  private const int SummonsOverlapWeightAdjustment = -5;

  private const string FrontlinerTag = "Front";
  private const string BacklinerTag = "Back";
  private const string FlexTag = "Flex";
  private const string LowAccuracyTag = "LowAccuracy";
  private const string DisablesEvasionTag = "DisablesEvasion";
  private const string CoreDefenseTag = "CoreDefense";
  private const string SummonsTag = "Summons";
  private const string PrefersFrontTag = "PrefersFront";
  private const string PrefersBackTag = "PrefersBack";
  private const int InitialWeight = 20;

  /// <summary>
  /// Generate a random EO5 party.
  /// </summary>
  /// <param name="mandatory">Which player characters to forcibly include in the randomization.</param>
  /// <param name="excluded">Which player characters to exclude from the randomization.</param>
  /// <param name="mode">Which configuration mode to use for determining the physical party layout.</param>
  public void RandomizeEO5(
    List<string> mandatory, 
    List<string> excluded, 
    PartyConfigurationModes mode = PartyConfigurationModes.Random)
  {
    LogConfigurations(mandatory, excluded);
    // Determine the physical party layout.
    var frontCount = 3;
    var backCount = 3;
    // Party storage initialization.
    var party = new List<PlayerCharacter>();
    // Create the map of characters and weights, initialized to 20. Filter out excluded/mandatory characters.
    ValidCharacters = PlayerCharacters
      .Where(pc => !excluded.Contains(pc.Name) && !mandatory.Contains(pc.Name))
      .ToDictionary(pc => pc, _ => InitialWeight);
    // Initialization. If there are any mandatory characters, put them in. If not, pick a random character.
    if (mandatory.Count > 0)
    {
      party.AddRange(mandatory.Select(m => PlayerCharacters.First(pc => pc.Name == m)));
      frontCount -= party.Count(pc => pc.Tags.Contains(FrontlinerTag));
      backCount -= party.Count(pc => pc.Tags.Contains(BacklinerTag));
    }
    else
    {
      var rolledIndex = Rng.Next(0, ValidCharacters.Count);
      var rolledCharacter = ValidCharacters.ToList()[rolledIndex].Key;
      party.Add(rolledCharacter);
      ValidCharacters.Remove(ValidCharacters.ToList()[rolledIndex].Key);
      if (rolledCharacter.Tags.Contains(FrontlinerTag))
      {
        frontCount -= 1;
      }
      else if (rolledCharacter.Tags.Contains(BacklinerTag))
      {
        backCount -= 1;
      }
      Logger.LogInformation("Seed character: {Seed}.", rolledCharacter.Name);
    }
    // Perform iterations until the party is full.
    while (party.Count < 5)
    {
      WeightIterationGeneric(party, 
        frontCount - party.Count(pc => pc.Tags.Contains(FrontlinerTag)), 
        backCount - party.Count(pc => pc.Tags.Contains(BacklinerTag)));
      WeightIterationEO5(party);
      RollPartyMember(party);
    }
    // Sort the selected characters into the front and back rows.
    var front = new List<PlayerCharacter>();
    var back = new List<PlayerCharacter>();
    front.AddRange(party.Where(pc => pc.Tags.Contains(FrontlinerTag)));
    back.AddRange(party.Where(pc => pc.Tags.Contains(BacklinerTag)));
    // If there are any spots left, we need to sort the flexes.
    if (front.Count + back.Count < 5)
    {
      // If there's room in the front, and any of the flexes are tagged with PreferFront, put them in the front row.
      var preferFrontFlexes = party.Where(pc => pc.Tags.Contains(PrefersFrontTag)).ToList();
      while (preferFrontFlexes.Count > 0 && front.Count < 3)
      {
        front.Add(preferFrontFlexes[0]);
        party.Remove(preferFrontFlexes[0]);
        preferFrontFlexes.Remove(preferFrontFlexes[0]);
      }
      // Do the same for PreferBack flexes.
      var preferBackFlexes = party.Where(pc => pc.Tags.Contains(PrefersBackTag)).ToList();
      while (preferBackFlexes.Count > 0 && back.Count < 3)
      {
        back.Add(preferBackFlexes[0]);
        party.Remove(preferBackFlexes[0]);
        preferBackFlexes.Remove(preferBackFlexes[0]);
      }
      // If there's any neutral flexes left, put them in the front first, then assign them based on the space left.
      var flexes = party.Where(pc => pc.Tags.Contains(FlexTag)).ToList();
      while (flexes.Count > 0 && (front.Count < 3 || back.Count < 3))
      {
        // If there's space in both the front and back rows, randomly pick which row to put the flex in.
        if (front.Count < 3 && back.Count < 3)
        {
          var row = Rng.Next(1) == 0 ? front : back;
          row.Add(flexes[0]);
        }
        // Otherwise, add the flexes to whatever row is open.
        else if (front.Count < 3 && back.Count >= 3)
        {
          front.Add(flexes[0]);
        }
        else if (front.Count >= 3 && back.Count < 3)
        {
          back.Add(flexes[0]);
        }
        flexes.Remove(flexes[0]);
      }
    }
    front = front.OrderBy(pc => pc.SortOrder).ToList();
    back = back.OrderBy(pc => pc.SortOrder).ToList();
    Logger.LogInformation("Front: {Format}", string.Join(" / ", front));
    Logger.LogInformation("Back: {Format}", string.Join(" / ", back));
  }

  /// <summary>
  /// Updates every valid character's weight based on the current party state, using game-agnostic factors.
  /// If any characters end up with a weight of less than 0 at the end of a weight iteration, they are removed
  /// from the valid characters pool. 
  /// </summary>
  /// <param name="party">The current party.</param>
  /// <param name="frontRemaining">How many front row slots haven't been taken by a frontliner.</param>
  /// <param name="backRemaining">How many back row slots haven't been taken by a backliner.</param>
  private void WeightIterationGeneric(
    List<PlayerCharacter> party,
    int frontRemaining,
    int backRemaining)
  {
    // Penalize frontliners when the front row no longer has any room.
    if (frontRemaining == 0)
    {
      AdjustWeightOfCharactersWithTag(FrontlinerTag, NoRoomWeightAdjustment, false);
    }
    // Do the same for backliners.
    if (backRemaining == 0)
    {
      AdjustWeightOfCharactersWithTag(BacklinerTag, NoRoomWeightAdjustment, false);
    }
    // If the party contains any characters tagged with LowAccuracy, increase the weight of any characters tagged
    // with DisableEvasion by the appropriate weight adjustment, multiplied by how many characters in the party
    // are tagged with LowAccuracy.
    if (party.Any(pc => pc.Tags.Contains(LowAccuracyTag)))
    {
      AdjustWeightOfCharactersWithTag(DisablesEvasionTag, 
        DisablesEvasionSynergyWeightAdjustment * party.Count(pc => pc.Tags.Contains(LowAccuracyTag)));
    }
    // Similarly, but to a lesser extent, if the party contains any characters tagged with DisablesEvasion,
    // increase the weight of any characters tagged with LowAccuracy.
    if (party.Any(pc => pc.Tags.Contains(DisablesEvasionTag)))
    {
      AdjustWeightOfCharactersWithTag(LowAccuracyTag, 
        LowAccuracySynergyWeightAdjustment * party.Count(pc => pc.Tags.Contains(DisablesEvasionTag)));
    }
    // If the party contains any characters tagged with CoreDefense, any characters that are also tagged with
    // CoreDefense are penalized.
    if (party.Any(pc => pc.Tags.Contains(CoreDefenseTag)))
    {
      AdjustWeightOfCharactersWithTag(CoreDefenseTag, CoreDefenseOverlapWeightAdjustment);
    }
    // If the party contains any characters tagged with Summons, any characters that are also tagged with
    // Summons are penalized.
    if (party.Any(pc => pc.Tags.Contains(SummonsTag)))
    {
      AdjustWeightOfCharactersWithTag(SummonsTag, SummonsOverlapWeightAdjustment);
    }
    // If any characters ended up with a weight of less than 0, most likely because their mandatory row no longer
    // has any room, they are booted out of the pool.
    foreach (var charAndWeight in ValidCharacters
               .Where(charAndWeight => charAndWeight.Value < 0))
    {
      Logger.LogInformation("Removing {Character}; their mandatory row has no more room.", charAndWeight.Key.Name);
      ValidCharacters.Remove(charAndWeight.Key);
    }
  }

  /// <summary>
  /// Updates every character's weight based on the current party state, using EO5-specifif factors.
  /// </summary>
  /// <param name="party">The current party.</param>
  private void WeightIterationEO5(List<PlayerCharacter> party)
  {
    
  }

  private void RollPartyMember(List<PlayerCharacter> party)
  {
    var upperBound = ValidCharacters.Sum(vc => vc.Value);
    var roll = Rng.Next(0, upperBound);
    var vcList = ValidCharacters.ToList()
      .OrderBy(vc => vc.Key.SortOrder);
    PlayerCharacter rolledCharacter = null;
    var threshold = 0;
    foreach (var vc in vcList)
    {
      threshold += vc.Value;
      if (roll < threshold)
      {
        rolledCharacter = vc.Key;
        break;
      }
    }
    ValidCharacters.Remove(rolledCharacter!);
    party.Add(rolledCharacter!);
  }

  /// <summary>
  /// Adjusts the weight of any characters in validChars that have the specified tag.
  /// </summary>
  /// <param name="tag">The tag that needs to be adjusted.</param>
  /// <param name="adjustment">The adjustment amount.</param>
  /// <param name="minZero">Whether weights after adjustment should be floored at 0.</param>
  private void AdjustWeightOfCharactersWithTag(string tag, int adjustment, bool minZero = true)
  {
    ValidCharacters
      .Where(vc => vc.Key.Tags.Contains(tag)).ToList()
      .ForEach(vc =>
      {
        if (minZero && (vc.Value + adjustment < 0))
        {
          ValidCharacters[vc.Key] = 0;
        }
        else
        {
          ValidCharacters[vc.Key] += adjustment;
        }
      });
  }

  /// <summary>
  /// Log which characters are forced to be included or excluded, because I will almost certainly become blind
  /// to that at some point.
  /// </summary>
  private void LogConfigurations(List<string> mandatory, List<string> excluded)
  {
    if (mandatory.Count > 0)
    {
      Logger.LogInformation("Forcing {MandatoryCount}.", string.Join(", ", mandatory));
    }
    if (excluded.Count > 0)
    {
      Logger.LogInformation("Excluding {Excluded}.", string.Join(", ", excluded));
    }
  }

  /// <summary>
  /// Options for determining the physical layout of the party.
  /// </summary>
  public enum PartyConfigurationModes
  {
    /// <summary>
    /// Let randomness determine whether the party is 3/2 or 2/3.
    /// </summary>
    Random,
    /// <summary>
    /// Force a 3/2 party.
    /// </summary>
    FrontHeavy,
    /// <summary>
    /// Force a 2/3 party.
    /// </summary>
    BackHeavy
  }
}