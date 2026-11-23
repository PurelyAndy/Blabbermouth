using System.Collections.Generic;
using System.Text.Json.Serialization;
using Blabbermouth.Data.Shockers;
using Blabbermouth.SttProviders;

namespace Blabbermouth.Data;

[JsonSerializable(typeof(PiShockSerialPayload))]
[JsonSerializable(typeof(PiShockSerialOperation))]
[JsonSerializable(typeof(PiShockApiPayload))]
[JsonSerializable(typeof(List<Shocker>))]
[JsonSerializable(typeof(LexicalResult))]
[JsonSerializable(typeof(DetailedSpeechRecognitionResultCollection))]
[JsonSerializable(typeof(List<PhraseEntry>))]
[JsonSerializable(typeof(List<Operation>))]
[JsonSerializable(typeof(OpenShockApiPayload))]
[JsonSerializable(typeof(List<OpenShockShock>))]
[JsonSerializable(typeof(OpenShockShock))]
[JsonSerializable(typeof(OpenShockSerialOperation))]
public sealed partial class JsonContext : JsonSerializerContext;