// Monta o texto da comanda impressa. Este arquivo não acessa a página, para que os testes
// automáticos consigam executá-lo fora do navegador.

const COLUNAS = 32;
const LINHA_DUPLA = '='.repeat(COLUNAS);
const LINHA_SIMPLES = '-'.repeat(COLUNAS);

// Símbolos que a normalização não converte sozinha.
const EQUIVALENTES = {
    '°': 'o', '‘': "'", '’': "'", '“': '"', '”': '"', '–': '-', '—': '-', '•': '-', '×': 'x', '⁄': '/', '\t': ' '
};

// ========== TEXTO ==========

// A impressora recebe só ASCII: acentos e símbolos viram equivalentes e emojis são removidos.
function limparTexto(texto) {
    return String(texto ?? '')
        .replace(/(\d)([¼½¾])/g, '$1 $2') // "1½" vira "1 1/2", e não "11/2"
        .normalize('NFKD')
        .replace(/[\u0300-\u036f]/g, '')
        .replace(/[^\x20-\x7e\n]/g, caractere => EQUIVALENTES[caractere] ?? '')
        .trim();
}

// A IA responde "Não Informado" quando não encontra um dado; para a comanda, isso é vazio.
function valorInformado(valor) {
    return limparTexto(valor).toLowerCase() === 'nao informado' ? '' : String(valor ?? '').trim();
}

function textoParaImpressao(valor) {
    return limparTexto(valorInformado(valor));
}

// O "R$" é impresso pela comanda, então sai do valor quando já vem junto.
function precoParaImpressao(valor) {
    return textoParaImpressao(valor).replace(/^(R\$\s*)+/i, '');
}

// Quebra entre palavras, sem descartar texto. As linhas seguintes ficam alinhadas à primeira.
function quebrarTexto(texto, inicio = '') {
    const largura = COLUNAS - inicio.length;
    const linhas = [];

    texto.split('\n').forEach(paragrafo => {
        let linha = '';

        paragrafo.split(' ').filter(Boolean).forEach(palavra => {
            if (linha && linha.length + 1 + palavra.length > largura) {
                linhas.push(linha);
                linha = '';
            }

            linha = linha ? `${linha} ${palavra}` : palavra;

            // Uma palavra maior que a linha não tem onde quebrar: continua na linha de baixo.
            while (linha.length > largura) {
                linhas.push(linha.slice(0, largura));
                linha = linha.slice(largura);
            }
        });

        if (linha) {
            linhas.push(linha);
        }
    });

    return linhas.map((linha, index) => (index === 0 ? inicio : ' '.repeat(inicio.length)) + linha);
}

// ========== CONFERÊNCIA ==========

function temPedido(comanda) {
    return (comanda.pedidos || []).some(pedido =>
        [pedido.item, pedido.tamanho, ...(pedido.acompanhamentos || [])].some(textoParaImpressao));
}

// Lista o que vai sair em branco no papel, para o operador confirmar antes de imprimir.
function listarPendencias(comanda) {
    const pendencias = [];

    if (!textoParaImpressao(comanda.nome)) {
        pendencias.push('Nome do cliente não informado');
    }

    comanda.pedidos.forEach((pedido, index) => {
        if (!textoParaImpressao(pedido.item)) {
            pendencias.push(`Pedido ${index + 1} sem o nome do item`);
        }

        pedido.acompanhamentos
            .filter(acompanhamento => !textoParaImpressao(acompanhamento))
            .forEach(acompanhamento => {
                pendencias.push(`Pedido ${index + 1}: o acompanhamento "${acompanhamento}" não pode ser impresso`);
            });
    });

    if (!precoParaImpressao(comanda.valor)) {
        pendencias.push('Preço não informado');
    }

    if (!textoParaImpressao(comanda.formaDePagamento)) {
        pendencias.push('Forma de pagamento não informada');
    }

    if (!textoParaImpressao(comanda.endereço)) {
        pendencias.push('Endereço não informado');
    }

    return pendencias;
}

// ========== COMANDA ==========

function linhasDoPedido(pedido) {
    const item = textoParaImpressao(pedido.item) || 'Item: ________'; // espaço para completar à caneta
    const tamanho = textoParaImpressao(pedido.tamanho);

    return [
        ...quebrarTexto(tamanho ? `${item} (${tamanho})` : item),
        ...pedido.acompanhamentos.flatMap(acompanhamento =>
            quebrarTexto(textoParaImpressao(acompanhamento), '  - '))
    ];
}

function linhasDoTotal(valor) {
    const rotulo = 'TOTAL:';
    const preco = precoParaImpressao(valor);

    if (!preco) {
        return [rotulo];
    }

    const total = `R$ ${preco}`;
    const espacos = COLUNAS - rotulo.length - total.length;

    return espacos > 0
        ? [rotulo + ' '.repeat(espacos) + total]
        : quebrarTexto(`${rotulo} ${total}`);
}

function gerarComanda(comanda) {
    const linhas = [
        LINHA_DUPLA,
        '        PEDIDO / COMANDA        ',
        LINHA_DUPLA,
        ...quebrarTexto(`Cliente: ${textoParaImpressao(comanda.nome)}`),
        LINHA_SIMPLES,
        ...comanda.pedidos.flatMap(pedido => [...linhasDoPedido(pedido), LINHA_SIMPLES]),
        ...linhasDoTotal(comanda.valor),
        ...quebrarTexto(`Pagamento: ${textoParaImpressao(comanda.formaDePagamento)}`),
        LINHA_SIMPLES,
        'Endereco:',
        ...quebrarTexto(textoParaImpressao(comanda.endereço)),
        LINHA_DUPLA
    ];

    return linhas.join('\n') + '\n\n\n\n'; // Espaço para corte do papel
}
