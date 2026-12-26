# Impressão térmica

[← Voltar ao README](../README.md)

Após a revisão, a aplicação monta a comanda em **texto simples**, sem comandos ESC/POS, e a envia ao RawBT, que a repassa à impressora:

```text
Frontend
   ↓
Texto da comanda
   ↓
Base64
   ↓
rawbt:base64,...
   ↓
RawBT
   ↓
Bluetooth
   ↓
Impressora térmica
```

O texto é montado em `wwwroot/impressao.js`, em linhas de **32 colunas** (constante `COLUNAS`):

- Textos longos continuam na linha de baixo, sem cortes
- Acentos e símbolos como `º` viram caracteres simples, e emojis são removidos
- Dados não informados saem em branco, depois de confirmados pelo operador

O RawBT não informa ao navegador se a comanda saiu no papel. Por isso, a interface informa apenas o envio e permite imprimir novamente a última comanda.

**A impressão foi validada fisicamente em ambiente real utilizando RawBT e uma impressora Bluetooth.**

> A impressão mudou depois dessa validação (textos longos, dados não informados e reimpressão), e a versão atual ainda não foi testada no papel.
