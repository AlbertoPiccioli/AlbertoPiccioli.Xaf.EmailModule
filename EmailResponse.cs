using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmailModule
{
    public class EmailResponse
    {
        public bool Success { get; private set; }
        public string ErrorMessage { get; private set; }
        public Exception Exception { get; private set; }

        // Costruttore per un'esecuzione riuscita
        public EmailResponse(bool success)
        {
            Success = success;
            ErrorMessage = string.Empty;
            Exception = null;
        }

        // Costruttore per un'esecuzione con errore
        public EmailResponse(string errorMessage, Exception exception = null)
        {
            Success = false;
            ErrorMessage = errorMessage;
            Exception = exception;
        }

        // Metodo statico di comodità per creare una risposta di successo
        public static EmailResponse SuccessResponse() => new EmailResponse(true);

        // Metodo statico di comodità per creare una risposta di errore
        public static EmailResponse ErrorResponse(string errorMessage, Exception exception = null)
        {
            if (exception != null)
                errorMessage = $"{errorMessage}: {exception.Message}";
            return new EmailResponse(errorMessage, exception);
        }
    }

}
