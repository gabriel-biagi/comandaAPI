using System.ComponentModel.DataAnnotations;

namespace comandaAPI.Models.DTOs.Request
{
    public class ComandaRequest
    {
        // The frontend shows the same limit (LIMITE_TEXTO in app.js).
        public const int MaxTextLength = 4000;

        [Required(ErrorMessage = "Informe o texto do pedido.")]
        [StringLength(MaxTextLength, ErrorMessage = "O texto pode ter no máximo {1} caracteres.")]
        public required string Text { get; set; }
    }
}
