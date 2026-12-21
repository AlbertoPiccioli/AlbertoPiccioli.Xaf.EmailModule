using System.Collections.Concurrent;
using EmailModule.BusinessObjects;
using FluentAssertions;
using Microsoft.Graph;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Serialization;
using Microsoft.Kiota.Abstractions.Store;
using MimeKit;
using Xunit;

namespace EmailModule.Tests;

/// <summary>
/// <c>SendMime</c> blocca su <c>GetAwaiter().GetResult()</c> e i chiamanti (XAF / Blazor Server)
/// girano sotto un <see cref="SynchronizationContext"/>. Se l'await dentro <c>SendMimeAsync</c> non
/// usa <c>ConfigureAwait(false)</c>, la continuazione viene accodata su quel contesto — tenuto
/// occupato dal blocco — e l'invio non ritorna mai: la mail parte ma il chiamante resta appeso.
/// </summary>
public class GraphSendMimeDeadlockTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void SendMime_SottoSynchronizationContext_NonVaInDeadlock()
    {
        var settings = new EmailSettings
        {
            Name = "EzDoc",
            Username = "noreply@example.com",
            Provider = EmailProvider.MicrosoftGraph,
            GraphSenderEmail = "noreply@example.com",
        };

        var adapter = new FakeRequestAdapter();
        var service = new GraphEmailService(settings, new GraphServiceClient(adapter));

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("EzDoc", "noreply@example.com"));
        message.To.Add(new MailboxAddress("Dest", "dest@example.org"));
        message.Subject = "Scadenzè";
        message.Body = new TextPart("html") { Text = "<p>Attività</p>" };

        var context = new SingleThreadedSynchronizationContext();
        EmailResponse result = null;

        var pumped = context.Run(() => result = service.SendMime(message), Timeout);

        pumped.Should().BeTrue("SendMime deve ritornare: senza ConfigureAwait(false) resta appeso sul contesto");
        result.Success.Should().BeTrue();
        adapter.Sent.Should().Be(1);
    }

    /// <summary>
    /// Contesto a thread singolo, nella forma che conta: le continuazioni sono accodate per essere
    /// eseguite dal thread del contesto. Se quel thread è bloccato dentro <c>GetResult()</c>, non le
    /// esegue mai. È il motivo per cui l'harness NON deve pompare la coda da un altro thread: lo
    /// farebbe sbloccare, e il test passerebbe anche col bug presente.
    /// </summary>
    private sealed class SingleThreadedSynchronizationContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object State)> _queue = new();

        public override void Post(SendOrPostCallback d, object state) => _queue.Enqueue((d, state));

        public int Pending => _queue.Count;

        /// <returns><c>false</c> se il lavoro non è terminato entro <paramref name="timeout"/>.</returns>
        public bool Run(Action work, TimeSpan timeout)
        {
            var thread = new Thread(() =>
            {
                SetSynchronizationContext(this);
                work();
            })
            { IsBackground = true };

            thread.Start();

            return thread.Join(timeout);
        }
    }

    /// <summary>Completa su un thread del pool, come farebbe una vera chiamata HTTP.</summary>
    private sealed class FakeRequestAdapter : IRequestAdapter
    {
        public int Sent;

        public ISerializationWriterFactory SerializationWriterFactory =>
            throw new NotSupportedException();

        public string BaseUrl { get; set; } = "https://graph.microsoft.com/v1.0";

        public async Task SendNoContentAsync(RequestInformation requestInfo,
            Dictionary<string, ParsableFactory<IParsable>> errorMapping = null,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            Interlocked.Increment(ref Sent);
        }

        public void EnableBackingStore(IBackingStoreFactory backingStoreFactory) { }

        public Task<ModelType> SendAsync<ModelType>(RequestInformation requestInfo,
            ParsableFactory<ModelType> factory,
            Dictionary<string, ParsableFactory<IParsable>> errorMapping = null,
            CancellationToken cancellationToken = default) where ModelType : IParsable
            => throw new NotSupportedException();

        public Task<IEnumerable<ModelType>> SendCollectionAsync<ModelType>(RequestInformation requestInfo,
            ParsableFactory<ModelType> factory,
            Dictionary<string, ParsableFactory<IParsable>> errorMapping = null,
            CancellationToken cancellationToken = default) where ModelType : IParsable
            => throw new NotSupportedException();

        public Task<ModelType> SendPrimitiveAsync<ModelType>(RequestInformation requestInfo,
            Dictionary<string, ParsableFactory<IParsable>> errorMapping = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IEnumerable<ModelType>> SendPrimitiveCollectionAsync<ModelType>(RequestInformation requestInfo,
            Dictionary<string, ParsableFactory<IParsable>> errorMapping = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<T> ConvertToNativeRequestAsync<T>(RequestInformation requestInfo,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
