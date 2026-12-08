using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexaVoxa.Core;

namespace NexaVoxa.Models;

/// <summary>When an agent speaks first.</summary>
public sealed record AgentGreeting : NexaVoxaModel
{
    /// <summary><c>enabled</c>, <c>after_caller</c> or <c>disabled</c> (see <see cref="GreetingMode"/>).</summary>
    [JsonPropertyName("mode")]
    public string? Mode { get; init; }

    /// <summary>Whether the caller can talk over the greeting.</summary>
    [JsonPropertyName("interruptible")]
    public bool? Interruptible { get; init; }
}

/// <summary>The language model an agent thinks with.</summary>
public sealed record AgentLlm : NexaVoxaModel
{
    /// <summary>The provider, e.g. <c>openai</c>.</summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    /// <summary>The model.</summary>
    [JsonPropertyName("model")]
    public string? Model { get; init; }

    /// <summary>The sampling temperature.</summary>
    [JsonPropertyName("temperature")]
    public double? Temperature { get; init; }
}

/// <summary>How an agent hears: speech to text.</summary>
public sealed record AgentStt : NexaVoxaModel
{
    /// <summary>The provider.</summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    /// <summary>The model.</summary>
    [JsonPropertyName("model")]
    public string? Model { get; init; }

    /// <summary>The language.</summary>
    [JsonPropertyName("language")]
    public string? Language { get; init; }

    /// <summary>Words to listen out for (names, products).</summary>
    [JsonPropertyName("keyterms")]
    public IReadOnlyList<string>? Keyterms { get; init; }
}

/// <summary>How an agent speaks: text to speech.</summary>
public sealed record AgentTts : NexaVoxaModel
{
    /// <summary>The provider.</summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    /// <summary>The model.</summary>
    [JsonPropertyName("model")]
    public string? Model { get; init; }

    /// <summary>The voice.</summary>
    [JsonPropertyName("voice")]
    public string? Voice { get; init; }

    /// <summary>The speaking speed.</summary>
    [JsonPropertyName("speed")]
    public double? Speed { get; init; }

    /// <summary>The language.</summary>
    [JsonPropertyName("language")]
    public string? Language { get; init; }

    /// <summary>How to say particular words.</summary>
    [JsonPropertyName("pronunciation_hints")]
    public IReadOnlyDictionary<string, JsonElement>? PronunciationHints { get; init; }

    /// <summary>Whether the voice is emotive.</summary>
    [JsonPropertyName("emotive")]
    public bool? Emotive { get; init; }

    /// <summary>Whether numbers, dates and the like are read out normalised.</summary>
    [JsonPropertyName("normalize")]
    public bool? Normalize { get; init; }
}

/// <summary>Turn-taking: how eagerly the agent answers, and when it hangs up.</summary>
public sealed record AgentConversation : NexaVoxaModel
{
    /// <summary><c>auto</c>, <c>low</c>, <c>medium</c> or <c>high</c>.</summary>
    [JsonPropertyName("eagerness")]
    public string? Eagerness { get; init; }

    /// <summary>The shortest speech that counts as the caller talking, in seconds.</summary>
    [JsonPropertyName("min_speech_secs")]
    public double? MinSpeechSecs { get; init; }

    /// <summary>Seconds of silence after which the agent hangs up.</summary>
    [JsonPropertyName("idle_hangup_secs")]
    public int? IdleHangupSecs { get; init; }

    /// <summary>A background sound.</summary>
    [JsonPropertyName("ambient_sound")]
    public string? AmbientSound { get; init; }

    /// <summary>A sound while the agent thinks: <c>keyboard</c>, <c>hold_music</c> or <c>office</c>.</summary>
    [JsonPropertyName("thinking_sound")]
    public string? ThinkingSound { get; init; }
}

/// <summary>What the agent does when a voicemail answers.</summary>
public sealed record AgentVoicemail : NexaVoxaModel
{
    /// <summary>Whether voicemail is detected.</summary>
    [JsonPropertyName("detection")]
    public bool? Detection { get; init; }

    /// <summary>Whether detection runs on outbound calls only.</summary>
    [JsonPropertyName("outbound_only")]
    public bool? OutboundOnly { get; init; }

    /// <summary><c>fast</c> or <c>accurate</c>.</summary>
    [JsonPropertyName("mode")]
    public string? Mode { get; init; }

    /// <summary><c>leave_message</c>, <c>hang_up</c> or <c>transfer</c>.</summary>
    [JsonPropertyName("action")]
    public string? Action { get; init; }

    /// <summary>The message to leave.</summary>
    [JsonPropertyName("message")]
    public string? Message { get; init; }

    /// <summary><c>static</c> or <c>dynamic</c>.</summary>
    [JsonPropertyName("message_mode")]
    public string? MessageMode { get; init; }

    /// <summary>The prompt a dynamic message is written from.</summary>
    [JsonPropertyName("prompt")]
    public string? Prompt { get; init; }

    /// <summary>The number to transfer to.</summary>
    [JsonPropertyName("transfer_number")]
    public string? TransferNumber { get; init; }
}

/// <summary>Recording and redaction.</summary>
public sealed record AgentPrivacy : NexaVoxaModel
{
    /// <summary>Whether calls are recorded.</summary>
    [JsonPropertyName("recording")]
    public bool? Recording { get; init; }

    /// <summary><c>off</c>, <c>pci</c> or <c>full</c> (see <see cref="RedactionMode"/>).</summary>
    [JsonPropertyName("redaction")]
    public string? Redaction { get; init; }

    /// <summary>Whether nothing said is kept after the call.</summary>
    [JsonPropertyName("zero_retention")]
    public bool? ZeroRetention { get; init; }
}

/// <summary>What is worked out after each call.</summary>
public sealed record AgentAnalysis : NexaVoxaModel
{
    /// <summary>Whether a summary is written.</summary>
    [JsonPropertyName("summary")]
    public bool? Summary { get; init; }

    /// <summary>Whether sentiment is scored.</summary>
    [JsonPropertyName("sentiment")]
    public bool? Sentiment { get; init; }
}

/// <summary>A value the agent collects during a call.</summary>
public sealed record AgentCaptureField : NexaVoxaModel
{
    /// <summary>The value's name in the call's captured data.</summary>
    [JsonPropertyName("key")]
    public string? Key { get; init; }

    /// <summary>What to collect, in plain words.</summary>
    [JsonPropertyName("label")]
    public string? Label { get; init; }

    /// <summary><c>text</c>, <c>phone</c>, <c>email</c>, <c>number</c>, <c>date</c> or <c>boolean</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary><c>extract</c> (from the transcript) or <c>system</c> (from call data).</summary>
    [JsonPropertyName("source")]
    public string? Source { get; init; }

    /// <summary>Whether it is collected.</summary>
    [JsonPropertyName("enabled")]
    public bool? Enabled { get; init; }

    /// <summary>Whether the agent reads it back to confirm.</summary>
    [JsonPropertyName("confirm")]
    public bool? Confirm { get; init; }

    /// <summary>Whether the agent insists on it.</summary>
    [JsonPropertyName("required")]
    public bool? Required { get; init; }
}

/// <summary>A voice agent.</summary>
public sealed record Agent : NexaVoxaModel
{
    /// <summary>The agent's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>agent</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The agent's name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>What the agent is told to do (its prompt).</summary>
    [JsonPropertyName("instructions")]
    public string? Instructions { get; init; }

    /// <summary>What the agent says first; null for no greeting.</summary>
    [JsonPropertyName("welcome_message")]
    public string? WelcomeMessage { get; init; }

    /// <summary>The language.</summary>
    [JsonPropertyName("language")]
    public string? Language { get; init; }

    /// <summary>The voice.</summary>
    [JsonPropertyName("voice")]
    public string? Voice { get; init; }

    /// <summary>The longest a call may last, in seconds.</summary>
    [JsonPropertyName("max_duration_secs")]
    public int? MaxDurationSecs { get; init; }

    /// <summary>The knowledge base the agent answers from.</summary>
    [JsonPropertyName("knowledge_base_id")]
    public string? KnowledgeBaseId { get; init; }

    /// <summary>When the agent speaks first.</summary>
    [JsonPropertyName("greeting")]
    public AgentGreeting? Greeting { get; init; }

    /// <summary>The language model.</summary>
    [JsonPropertyName("llm")]
    public AgentLlm? Llm { get; init; }

    /// <summary>Speech to text.</summary>
    [JsonPropertyName("stt")]
    public AgentStt? Stt { get; init; }

    /// <summary>Text to speech.</summary>
    [JsonPropertyName("tts")]
    public AgentTts? Tts { get; init; }

    /// <summary>Settings of a realtime (speech to speech) model.</summary>
    [JsonPropertyName("realtime_options")]
    public IReadOnlyDictionary<string, JsonElement>? RealtimeOptions { get; init; }

    /// <summary>Turn-taking.</summary>
    [JsonPropertyName("conversation")]
    public AgentConversation? Conversation { get; init; }

    /// <summary>Voicemail handling.</summary>
    [JsonPropertyName("voicemail")]
    public AgentVoicemail? Voicemail { get; init; }

    /// <summary>Recording and redaction.</summary>
    [JsonPropertyName("privacy")]
    public AgentPrivacy? Privacy { get; init; }

    /// <summary>Post-call analysis.</summary>
    [JsonPropertyName("analysis")]
    public AgentAnalysis? Analysis { get; init; }

    /// <summary>The agent's tools, each an object with a <c>type</c>.</summary>
    [JsonPropertyName("tools")]
    public IReadOnlyList<IReadOnlyDictionary<string, JsonElement>>? Tools { get; init; }

    /// <summary>Values the agent collects during a call.</summary>
    [JsonPropertyName("capture_fields")]
    public IReadOnlyList<AgentCaptureField>? CaptureFields { get; init; }

    /// <summary>When the agent was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the agent was last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset? UpdatedAt { get; init; }
}

/// <summary>A template to copy with <c>Agents.CreateAsync(new() { TemplateId = ... })</c>.</summary>
public sealed record AgentTemplate : NexaVoxaModel
{
    /// <summary>The template's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>agent_template</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The template's name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The greeting an agent made from it starts with.</summary>
    [JsonPropertyName("welcome_message")]
    public string? WelcomeMessage { get; init; }

    /// <summary>The language.</summary>
    [JsonPropertyName("language")]
    public string? Language { get; init; }
}

/// <summary>Every agent template.</summary>
public sealed record AgentTemplateList : ListObject<AgentTemplate>;

/// <summary>
/// Providers, models, voices and languages an agent can use. Each <c>*Providers</c> value is
/// keyed by provider name; see the API reference for the keys of each entry.
/// </summary>
public sealed record AgentOptions : NexaVoxaModel
{
    /// <summary>The object type: <c>agent_options</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Language model providers and their models.</summary>
    [JsonPropertyName("llm_providers")]
    public IReadOnlyDictionary<string, JsonElement>? LlmProviders { get; init; }

    /// <summary>Speech-to-text providers, models and languages.</summary>
    [JsonPropertyName("stt_providers")]
    public IReadOnlyDictionary<string, JsonElement>? SttProviders { get; init; }

    /// <summary>Text-to-speech providers, models, voices and languages.</summary>
    [JsonPropertyName("tts_providers")]
    public IReadOnlyDictionary<string, JsonElement>? TtsProviders { get; init; }

    /// <summary>Realtime models and their settings.</summary>
    [JsonPropertyName("realtime_options")]
    public IReadOnlyDictionary<string, JsonElement>? RealtimeOptions { get; init; }

    /// <summary>The greeting modes.</summary>
    [JsonPropertyName("greeting_modes")]
    public IReadOnlyList<string>? GreetingModes { get; init; }
}

/// <summary>A publishable key (<c>pk_...</c>) for browser calls to one agent.</summary>
public sealed record WebCallKey : NexaVoxaModel
{
    /// <summary>The key's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>web_call_key</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The agent it starts calls with.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>The key's name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The publishable key, <c>pk_...</c>. <c>ToString()</c> shows only its prefix.</summary>
    [JsonPropertyName("public_key")]
    public string? PublicKey { get; init; }

    /// <summary>The websites that may use it.</summary>
    [JsonPropertyName("allowed_origins")]
    public IReadOnlyList<string>? AllowedOrigins { get; init; }

    /// <summary>Whether it works.</summary>
    [JsonPropertyName("enabled")]
    public bool? Enabled { get; init; }

    /// <summary>The most calls a day.</summary>
    [JsonPropertyName("daily_call_limit")]
    public int? DailyCallLimit { get; init; }

    /// <summary>The most calls at once.</summary>
    [JsonPropertyName("max_concurrent")]
    public int? MaxConcurrent { get; init; }

    /// <summary>Whether a Turnstile token is required.</summary>
    [JsonPropertyName("captcha_enabled")]
    public bool? CaptchaEnabled { get; init; }

    /// <summary>Your Cloudflare Turnstile site key.</summary>
    [JsonPropertyName("turnstile_site_key")]
    public string? TurnstileSiteKey { get; init; }

    /// <summary>Write-only: reads show it masked (and so does <c>ToString()</c>).</summary>
    [JsonPropertyName("turnstile_secret")]
    public string? TurnstileSecret { get; init; }

    /// <summary>When the key was made.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the key was last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>When the key last started a call.</summary>
    [JsonPropertyName("last_used_at")]
    public DateTimeOffset? LastUsedAt { get; init; }

    /// <summary>Prints the fields, with <see cref="PublicKey"/> and <see cref="TurnstileSecret"/> masked.</summary>
    /// <param name="builder">The text being built.</param>
    /// <returns>Whether anything was written.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Id = ").Append(Id)
            .Append(", Object = ").Append(Object)
            .Append(", AgentId = ").Append((object?)AgentId)
            .Append(", Name = ").Append(Name)
            .Append(", PublicKey = ").Append(Masked.Secret(PublicKey))
            .Append(", AllowedOrigins = ").Append((object?)AllowedOrigins)
            .Append(", Enabled = ").Append((object?)Enabled)
            .Append(", DailyCallLimit = ").Append((object?)DailyCallLimit)
            .Append(", MaxConcurrent = ").Append((object?)MaxConcurrent)
            .Append(", CaptchaEnabled = ").Append((object?)CaptchaEnabled)
            .Append(", TurnstileSiteKey = ").Append(TurnstileSiteKey)
            .Append(", TurnstileSecret = ").Append(Masked.Secret(TurnstileSecret))
            .Append(", CreatedAt = ").Append((object?)CreatedAt)
            .Append(", UpdatedAt = ").Append((object?)UpdatedAt)
            .Append(", LastUsedAt = ").Append((object?)LastUsedAt);
        return true;
    }
}

/// <summary>An agent's publishable keys.</summary>
public sealed record WebCallKeyList : ListObject<WebCallKey>;
