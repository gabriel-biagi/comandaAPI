# Processamento com IA

[← Voltar ao README](../README.md)

O endpoint de comandas recebe o texto original:

```json
{
  "text": "Gabriel, quero um açaí 500ml com paçoca e leite ninho. R$ 25 no Pix..."
}
```

O texto pode ter até **4.000 caracteres**. Acima disso, a interface e a API recusam a mensagem sem truncar, e o texto continua na tela.

O `ComandaService` envia o conteúdo para a Groq utilizando um prompt estruturado e transforma a resposta em um `ComandaResponse`. O formato é exigido com [Structured Outputs](https://console.groq.com/docs/structured-outputs) em modo estrito: ao mudar `ComandaResponse`, atualize também o esquema em `ComandaService`.

Exemplo:

```json
{
  "nome": "Gabriel",
  "pedidos": [
    {
      "item": "Açaí",
      "tamanho": "500ml",
      "acompanhamentos": [
        "Paçoca",
        "Leite Ninho"
      ]
    }
  ],
  "valor": "25,00",
  "formaDePagamento": "Pix",
  "endereço": "Não Informado"
}
```

O resultado não é enviado diretamente para impressão. O frontend apresenta os dados para **revisão e edição**, permitindo que o operador corrija ou complemente as informações antes da geração da comanda.

## Falhas da Groq

A API retorna **502 Bad Gateway** com uma mensagem própria para cada situação, e o frontend a mostra ao operador:

| Situação | Nova tentativa | O que o operador vê |
|---|---|---|
| Limite de uso atingido | Não | Quanto tempo esperar |
| Chave inválida | Não | Avisar o administrador |
| Groq fora do ar | Uma | IA indisponível no momento |
| Falha de rede | Uma | Verificar a internet |
| Mais de 15 segundos sem resposta | Uma | A IA demorou demais |
| Resposta fora do formato | Não | A IA não conseguiu interpretar |

O texto do pedido continua na tela, e a comanda pode ser preenchida à mão. O status e a resposta da Groq são registrados no log para investigação.
