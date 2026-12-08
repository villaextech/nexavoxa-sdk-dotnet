using System.Collections.Generic;

namespace NexaVoxa.Models;

/// <summary>When an agent speaks first. Only the fields you set are sent.</summary>
public sealed class AgentGreetingParams : ApiParams
{
    /// <summary><c>enabled</c> (the agent speaks first), <c>after_caller</c> or <c>disabled</c> (see <see cref="GreetingMode"/>).</summary>
    public string? Mode { get => Get<string?>("mode"); set => SetNullable("mode", value); }

    /// <summary>Whether the caller can talk over the greeting.</summary>
    public bool? Interruptible { get => Get<bool?>("interruptible"); set => SetNullable("interruptible", value); }
}

/// <summary>The language model. Only the fields you set are sent.</summary>
public sealed class AgentLlmParams : ApiParams
{
    /// <summary>The provider (see <c>Agents.GetOptionsAsync</c>).</summary>
    public string? Provider { get => Get<string?>("provider"); set => SetNullable("provider", value); }

    /// <summary>The model.</summary>
    public string? Model { get => Get<string?>("model"); set => SetNullable("model", value); }

    /// <summary>The sampling temperature.</summary>
    public double? Temperature { get => Get<double?>("temperature"); set => SetNullable("temperature", value); }
}

/// <summary>Speech to text. Only the fields you set are sent.</summary>
public sealed class AgentSttParams : ApiParams
{
    /// <summary>The provider.</summary>
    public string? Provider { get => Get<string?>("provider"); set => SetNullable("provider", value); }

    /// <summary>The model.</summary>
    public string? Model { get => Get<string?>("model"); set => SetNullable("model", value); }

    /// <summary>The language.</summary>
    public string? Language { get => Get<string?>("language"); set => SetNullable("language", value); }

    /// <summary>Words to listen out for (names, products).</summary>
    public IReadOnlyList<string>? Keyterms { get => Get<IReadOnlyList<string>?>("keyterms"); set => SetNullable("keyterms", value); }
}

/// <summary>Text to speech. Only the fields you set are sent.</summary>
public sealed class AgentTtsParams : ApiParams
{
    /// <summary>The provider.</summary>
    public string? Provider { get => Get<string?>("provider"); set => SetNullable("provider", value); }

    /// <summary>The model.</summary>
    public string? Model { get => Get<string?>("model"); set => SetNullable("model", value); }

    /// <summary>The voice.</summary>
    public string? Voice { get => Get<string?>("voice"); set => SetNullable("voice", value); }

    /// <summary>The speaking speed.</summary>
    public double? Speed { get => Get<double?>("speed"); set => SetNullable("speed", value); }

    /// <summary>The language.</summary>
    public string? Language { get => Get<string?>("language"); set => SetNullable("language", value); }

    /// <summary>How to say particular words: word, then how to say it.</summary>
    public IReadOnlyDictionary<string, string>? PronunciationHints
    {
        get => Get<IReadOnlyDictionary<string, string>?>("pronunciation_hints");
        set => SetNullable("pronunciation_hints", value);
    }

    /// <summary>Whether the voice is emotive.</summary>
    public bool? Emotive { get => Get<bool?>("emotive"); set => SetNullable("emotive", value); }

    /// <summary>Whether numbers, dates and the like are read out normalised.</summary>
    public bool? Normalize { get => Get<bool?>("normalize"); set => SetNullable("normalize", value); }
}

/// <summary>Turn-taking. Only the fields you set are sent.</summary>
public sealed class AgentConversationParams : ApiParams
{
    /// <summary><c>auto</c>, <c>low</c>, <c>medium</c> or <c>high</c>.</summary>
    public string? Eagerness { get => Get<string?>("eagerness"); set => SetNullable("eagerness", value); }

    /// <summary>The shortest speech that counts as the caller talking, in seconds.</summary>
    public double? MinSpeechSecs { get => Get<double?>("min_speech_secs"); set => SetNullable("min_speech_secs", value); }

    /// <summary>Seconds of silence after which the agent hangs up.</summary>
    public int? IdleHangupSecs { get => Get<int?>("idle_hangup_secs"); set => SetNullable("idle_hangup_secs", value); }

    /// <summary>A background sound.</summary>
    public string? AmbientSound { get => Get<string?>("ambient_sound"); set => SetNullable("ambient_sound", value); }

    /// <summary><c>keyboard</c>, <c>hold_music</c> or <c>office</c>.</summary>
    public string? ThinkingSound { get => Get<string?>("thinking_sound"); set => SetNullable("thinking_sound", value); }
}

/// <summary>Voicemail handling. Only the fields you set are sent.</summary>
public sealed class AgentVoicemailParams : ApiParams
{
    /// <summary>Whether voicemail is detected.</summary>
    public bool? Detection { get => Get<bool?>("detection"); set => SetNullable("detection", value); }

    /// <summary>Whether detection runs on outbound calls only.</summary>
    public bool? OutboundOnly { get => Get<bool?>("outbound_only"); set => SetNullable("outbound_only", value); }

    /// <summary><c>fast</c> or <c>accurate</c>.</summary>
    public string? Mode { get => Get<string?>("mode"); set => SetNullable("mode", value); }

    /// <summary><c>leave_message</c>, <c>hang_up</c> or <c>transfer</c>.</summary>
    public string? Action { get => Get<string?>("action"); set => SetNullable("action", value); }

    /// <summary>The message to leave.</summary>
    public string? Message { get => Get<string?>("message"); set => SetNullable("message", value); }

    /// <summary><c>static</c> or <c>dynamic</c>.</summary>
    public string? MessageMode { get => Get<string?>("message_mode"); set => SetNullable("message_mode", value); }

    /// <summary>The prompt a dynamic message is written from.</summary>
    public string? Prompt { get => Get<string?>("prompt"); set => SetNullable("prompt", value); }

    /// <summary>The number to transfer to.</summary>
    public string? TransferNumber { get => Get<string?>("transfer_number"); set => SetNullable("transfer_number", value); }
}

/// <summary>Recording and redaction. Only the fields you set are sent.</summary>
public sealed class AgentPrivacyParams : ApiParams
{
    /// <summary>Whether calls are recorded.</summary>
    public bool? Recording { get => Get<bool?>("recording"); set => SetNullable("recording", value); }

    /// <summary><c>off</c>, <c>pci</c> or <c>full</c> (see <see cref="RedactionMode"/>).</summary>
    public string? Redaction { get => Get<string?>("redaction"); set => SetNullable("redaction", value); }

    /// <summary>Whether nothing said is kept after the call.</summary>
    public bool? ZeroRetention { get => Get<bool?>("zero_retention"); set => SetNullable("zero_retention", value); }
}

/// <summary>Post-call analysis. Only the fields you set are sent.</summary>
public sealed class AgentAnalysisParams : ApiParams
{
    /// <summary>Whether a summary is written.</summary>
    public bool? Summary { get => Get<bool?>("summary"); set => SetNullable("summary", value); }

    /// <summary>Whether sentiment is scored.</summary>
    public bool? Sentiment { get => Get<bool?>("sentiment"); set => SetNullable("sentiment", value); }
}

/// <summary>A value for the agent to collect during a call. <see cref="Key"/> and <see cref="Label"/> are required.</summary>
public sealed class AgentCaptureFieldParams : ApiParams
{
    /// <summary>Creates a capture field; set <see cref="Key"/> and <see cref="Label"/>.</summary>
    public AgentCaptureFieldParams()
        : base("key", "label")
    {
    }

    /// <summary>Required. The value's name in the call's captured data: lowercase letters, digits, <c>_</c>.</summary>
    public string Key { get => Get<string>("key"); set => SetOptional("key", value); }

    /// <summary>Required. What to collect, in plain words, e.g. <c>Email address</c>.</summary>
    public string Label { get => Get<string>("label"); set => SetOptional("label", value); }

    /// <summary><c>text</c>, <c>phone</c>, <c>email</c>, <c>number</c>, <c>date</c> or <c>boolean</c>.</summary>
    public string? Type { get => Get<string?>("type"); set => SetOptional("type", value); }

    /// <summary><c>extract</c> (from the transcript) or <c>system</c> (from call data).</summary>
    public string? Source { get => Get<string?>("source"); set => SetOptional("source", value); }

    /// <summary>Whether it is collected.</summary>
    public bool? Enabled { get => Get<bool?>("enabled"); set => SetOptional("enabled", value); }

    /// <summary>Whether the agent reads it back to confirm.</summary>
    public bool? Confirm { get => Get<bool?>("confirm"); set => SetOptional("confirm", value); }

    /// <summary>Whether the agent insists on it.</summary>
    public bool? Required { get => Get<bool?>("required"); set => SetOptional("required", value); }
}

/// <summary>The settings an agent is created or updated with. Only the fields you set are sent.</summary>
public abstract class AgentSettingsParams : ApiParams
{
    private protected AgentSettingsParams()
    {
    }

    /// <summary>The agent's name.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>What the agent is told to do (its prompt).</summary>
    public string? Instructions { get => Get<string?>("instructions"); set => SetNullable("instructions", value); }

    /// <summary>What the agent says first. Null turns the greeting off.</summary>
    public string? WelcomeMessage { get => Get<string?>("welcome_message"); set => SetNullable("welcome_message", value); }

    /// <summary>The language.</summary>
    public string? Language { get => Get<string?>("language"); set => SetNullable("language", value); }

    /// <summary>The voice.</summary>
    public string? Voice { get => Get<string?>("voice"); set => SetNullable("voice", value); }

    /// <summary>The knowledge base the agent answers from. Null detaches it.</summary>
    public string? KnowledgeBaseId { get => Get<string?>("knowledge_base_id"); set => SetNullable("knowledge_base_id", value); }

    /// <summary>The longest a call may last, in seconds (campaigns need it).</summary>
    public int? MaxDurationSecs { get => Get<int?>("max_duration_secs"); set => SetNullable("max_duration_secs", value); }

    /// <summary>When the agent speaks first. Groups merge per key on an update.</summary>
    public AgentGreetingParams? Greeting { get => Get<AgentGreetingParams?>("greeting"); set => SetNullable("greeting", value); }

    /// <summary>The language model.</summary>
    public AgentLlmParams? Llm { get => Get<AgentLlmParams?>("llm"); set => SetNullable("llm", value); }

    /// <summary>Speech to text.</summary>
    public AgentSttParams? Stt { get => Get<AgentSttParams?>("stt"); set => SetNullable("stt", value); }

    /// <summary>Text to speech.</summary>
    public AgentTtsParams? Tts { get => Get<AgentTtsParams?>("tts"); set => SetNullable("tts", value); }

    /// <summary>Settings of a realtime (speech to speech) model.</summary>
    public IReadOnlyDictionary<string, object?>? RealtimeOptions
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("realtime_options");
        set => SetNullable("realtime_options", value);
    }

    /// <summary>Turn-taking.</summary>
    public AgentConversationParams? Conversation { get => Get<AgentConversationParams?>("conversation"); set => SetNullable("conversation", value); }

    /// <summary>Voicemail handling.</summary>
    public AgentVoicemailParams? Voicemail { get => Get<AgentVoicemailParams?>("voicemail"); set => SetNullable("voicemail", value); }

    /// <summary>Recording and redaction.</summary>
    public AgentPrivacyParams? Privacy { get => Get<AgentPrivacyParams?>("privacy"); set => SetNullable("privacy", value); }

    /// <summary>Post-call analysis.</summary>
    public AgentAnalysisParams? Analysis { get => Get<AgentAnalysisParams?>("analysis"); set => SetNullable("analysis", value); }

    /// <summary>The agent's tools, each an object with a <c>type</c>. Replaces the whole list on an update.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, object?>>? Tools
    {
        get => Get<IReadOnlyList<IReadOnlyDictionary<string, object?>>?>("tools");
        set => SetNullable("tools", value);
    }

    /// <summary>Values to collect during a call. Replaces the whole list on an update.</summary>
    public IReadOnlyList<AgentCaptureFieldParams>? CaptureFields
    {
        get => Get<IReadOnlyList<AgentCaptureFieldParams>?>("capture_fields");
        set => SetNullable("capture_fields", value);
    }
}

/// <summary>
/// A new agent: start from <see cref="TemplateId"/> (see <c>Agents.ListTemplatesAsync</c>) or a
/// one-sentence <see cref="Description"/> the agent is drafted from, then set anything else on top.
/// </summary>
public sealed class AgentCreateParams : AgentSettingsParams
{
    /// <summary>The template to copy.</summary>
    public long? TemplateId { get => Get<long?>("template_id"); set => SetNullable("template_id", value); }

    /// <summary>One sentence about what the agent does, to draft it from.</summary>
    public string? Description { get => Get<string?>("description"); set => SetNullable("description", value); }
}

/// <summary>
/// Changes to an agent. Only the fields you set change; null is a value here
/// (<c>WelcomeMessage = null</c> turns the greeting off, <c>KnowledgeBaseId = null</c> detaches
/// the knowledge base). Groups (<c>Llm</c>, <c>Tts</c>, ...) merge per key; <c>Tools</c> and
/// <c>CaptureFields</c> replace the whole list.
/// </summary>
public sealed class AgentUpdateParams : AgentSettingsParams;

/// <summary>A new publishable key. <see cref="AllowedOrigins"/> is required.</summary>
public sealed class WebCallKeyCreateParams : ApiParams
{
    /// <summary>Creates a key; set <see cref="AllowedOrigins"/>.</summary>
    public WebCallKeyCreateParams()
        : base("allowed_origins")
    {
    }

    /// <summary>
    /// Required. The websites that may use it, e.g. <c>https://www.example.com</c> (https, or http
    /// for localhost).
    /// </summary>
    public IReadOnlyList<string> AllowedOrigins
    {
        get => Get<IReadOnlyList<string>>("allowed_origins");
        set => SetOptional("allowed_origins", value);
    }

    /// <summary>The key's name.</summary>
    public string? Name { get => Get<string?>("name"); set => SetOptional("name", value); }

    /// <summary>Whether it works.</summary>
    public bool? Enabled { get => Get<bool?>("enabled"); set => SetOptional("enabled", value); }

    /// <summary>The most calls a day.</summary>
    public int? DailyCallLimit { get => Get<int?>("daily_call_limit"); set => SetOptional("daily_call_limit", value); }

    /// <summary>The most calls at once.</summary>
    public int? MaxConcurrent { get => Get<int?>("max_concurrent"); set => SetOptional("max_concurrent", value); }

    /// <summary>Whether a Turnstile token is required (your own Turnstile widget).</summary>
    public bool? CaptchaEnabled { get => Get<bool?>("captcha_enabled"); set => SetOptional("captcha_enabled", value); }

    /// <summary>Your Cloudflare Turnstile site key.</summary>
    public string? TurnstileSiteKey { get => Get<string?>("turnstile_site_key"); set => SetNullable("turnstile_site_key", value); }

    /// <summary>Your Cloudflare Turnstile secret.</summary>
    public string? TurnstileSecret { get => Get<string?>("turnstile_secret"); set => SetNullable("turnstile_secret", value); }
}

/// <summary>
/// Changes to a publishable key. Only the fields you set change. <c>Enabled = false</c> switches
/// the key off; <c>TurnstileSiteKey = null</c> or <c>TurnstileSecret = null</c> clears it.
/// </summary>
public sealed class WebCallKeyUpdateParams : ApiParams
{
    /// <summary>The key's name.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>The websites that may use it.</summary>
    public IReadOnlyList<string>? AllowedOrigins
    {
        get => Get<IReadOnlyList<string>?>("allowed_origins");
        set => SetNullable("allowed_origins", value);
    }

    /// <summary>Whether it works.</summary>
    public bool? Enabled { get => Get<bool?>("enabled"); set => SetNullable("enabled", value); }

    /// <summary>The most calls a day.</summary>
    public int? DailyCallLimit { get => Get<int?>("daily_call_limit"); set => SetNullable("daily_call_limit", value); }

    /// <summary>The most calls at once.</summary>
    public int? MaxConcurrent { get => Get<int?>("max_concurrent"); set => SetNullable("max_concurrent", value); }

    /// <summary>Whether a Turnstile token is required.</summary>
    public bool? CaptchaEnabled { get => Get<bool?>("captcha_enabled"); set => SetNullable("captcha_enabled", value); }

    /// <summary>Your Cloudflare Turnstile site key; null clears it.</summary>
    public string? TurnstileSiteKey { get => Get<string?>("turnstile_site_key"); set => SetNullable("turnstile_site_key", value); }

    /// <summary>Your Cloudflare Turnstile secret; null clears it.</summary>
    public string? TurnstileSecret { get => Get<string?>("turnstile_secret"); set => SetNullable("turnstile_secret", value); }
}
