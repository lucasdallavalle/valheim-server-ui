using System;
using System.Collections.Generic;
using System.Linq;

namespace ValheimUI.Agent;

internal static class WorldRules
{
	private static readonly WorldModifiers[] Modifiers = new WorldModifiers[5]
	{
		WorldModifiers.Combat,
		WorldModifiers.DeathPenalty,
		WorldModifiers.Resources,
		WorldModifiers.Raids,
		WorldModifiers.Portals
	};

	private static readonly string[] Toggles = new string[5] { "nobuildcost", "playerevents", "passivemobs", "nomap", "fire" };

	public static CommandResult Apply(ZNet znet, Dictionary<string, string> args)
	{
		ZoneSystem instance = ZoneSystem.instance;
		World world = ZNet.World;
		if (instance == null || world == null || Game.instance == null || args == null || !args.TryGetValue("world", out var value) || !string.Equals(value, world.m_name, StringComparison.Ordinal))
		{
			return Failed("The requested world is not running.");
		}
		Dictionary<string, string> dictionary = instance.GetGlobalKeys().ToDictionary(KeyName, StringComparer.Ordinal);
		Dictionary<string, string> dictionary2 = new Dictionary<string, string>(dictionary, StringComparer.Ordinal);
		string text = ComputeChanges(args, dictionary2);
		if (text != null)
		{
			return Failed(text);
		}
		try
		{
			WriteKeys(instance, dictionary, dictionary2);
			if (!new HashSet<string>(instance.GetGlobalKeys(), StringComparer.Ordinal).SetEquals(dictionary2.Values))
			{
				throw new InvalidOperationException("Valheim did not apply the expected world rules.");
			}
			znet.Save(sync: false);
			return new CommandResult
			{
				Ok = true,
				Message = "World rules applied. World save requested."
			};
		}
		catch
		{
			WriteKeys(instance, instance.GetGlobalKeys().ToDictionary(KeyName, StringComparer.Ordinal), dictionary);
			throw;
		}
	}

	private static string ComputeChanges(Dictionary<string, string> args, Dictionary<string, string> desired)
	{
		string[] array2;
		if (args.TryGetValue("preset", out var presetName))
		{
			ServerOptionsGUI instance = ServerOptionsGUI.m_instance;
			if (instance == null)
			{
				return "Valheim's world rule definitions are unavailable.";
			}
			KeySlider[] componentsInChildren = instance.m_modifiersRoot.GetComponentsInChildren<KeySlider>(includeInactive: true);
			KeyButton[] componentsInChildren2 = instance.m_presetsRoot.GetComponentsInChildren<KeyButton>(includeInactive: true);
			string[] array = Array.Empty<string>();
			if (!string.IsNullOrEmpty(presetName))
			{
				KeyButton keyButton = componentsInChildren2.FirstOrDefault((KeyButton p) => string.Equals(p.m_preset.ToString(), presetName, StringComparison.OrdinalIgnoreCase));
				if (keyButton == null)
				{
					return "This game version does not define the requested preset.";
				}
				array = keyButton.m_keys.ToArray();
			}
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
			array2 = array;
			foreach (string raw in array2)
			{
				dictionary[KeyName(raw)] = Normalize(raw);
			}
			if (args.TryGetValue("reset", out var value) && value == "true")
			{
				foreach (string item in componentsInChildren2.SelectMany((KeyButton p) => p.m_keys))
				{
					desired.Remove(KeyName(item));
				}
				foreach (KeyValuePair<string, string> item2 in dictionary)
				{
					desired[item2.Key] = item2.Value;
				}
			}
			WorldModifiers[] modifiers = Modifiers;
			for (int num = 0; num < modifiers.Length; num++)
			{
				WorldModifiers modifier = modifiers[num];
				if (!args.TryGetValue(modifier.ToString().ToLowerInvariant(), out var value2))
				{
					continue;
				}
				KeySlider keySlider = componentsInChildren.FirstOrDefault((KeySlider s) => s.m_modifier == modifier);
				if (keySlider == null)
				{
					return "This game version does not define the requested world rule.";
				}
				HashSet<string> hashSet = new HashSet<string>(keySlider.m_settings.SelectMany((KeySlider.SliderSetting s) => s.m_keys).Select(KeyName));
				foreach (string item3 in hashSet)
				{
					desired.Remove(item3);
				}
				if (value2.Length == 0)
				{
					foreach (string item4 in hashSet)
					{
						if (dictionary.TryGetValue(item4, out var value3))
						{
							desired[item4] = value3;
						}
					}
					continue;
				}
				KeySlider.SliderSetting sliderSetting = keySlider.m_settings.FirstOrDefault((KeySlider.SliderSetting s) => string.Equals(value2, s.m_modifierValue.ToString(), StringComparison.OrdinalIgnoreCase));
				if (sliderSetting == null)
				{
					return "This game version does not support the selected world rule value.";
				}
				foreach (string key in sliderSetting.m_keys)
				{
					desired[KeyName(key)] = Normalize(key);
				}
			}
		}
		array2 = Toggles;
		foreach (string text in array2)
		{
			if (args.TryGetValue(text, out var value4))
			{
				if (!bool.TryParse(value4, out var result))
				{
					return "World keys must be enabled or disabled.";
				}
				if (result)
				{
					desired[text] = text;
				}
				else
				{
					desired.Remove(text);
				}
			}
		}
		desired.Remove("preset");
		return null;
	}

	private static void WriteKeys(ZoneSystem zones, Dictionary<string, string> before, Dictionary<string, string> after)
	{
		foreach (KeyValuePair<string, string> item in before)
		{
			if (!after.ContainsKey(item.Key))
			{
				zones.RemoveGlobalKey(item.Key);
			}
		}
		foreach (KeyValuePair<string, string> item2 in after)
		{
			if (!before.TryGetValue(item2.Key, out var value) || !string.Equals(value, item2.Value, StringComparison.Ordinal))
			{
				zones.SetGlobalKey(item2.Value);
			}
		}
	}

	private static string Normalize(string raw)
	{
		return raw.Trim().ToLowerInvariant();
	}

	private static string KeyName(string raw)
	{
		return Normalize(raw).Split(' ')[0];
	}

	private static CommandResult Failed(string message)
	{
		return new CommandResult
		{
			Ok = false,
			Message = message
		};
	}
}
