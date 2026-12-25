package lat.andrigo.landrop;

import android.content.Context;
import android.os.LocaleList;
import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/** O app fala a lingua do celular. As traducoes sao as mesmas do PC (idiomas/textos.txt); no codigo os textos ficam em portugues. */
final class Lang {
    private static final List<String> ALL = Arrays.asList("pt", "en", "es", "fr", "zh", "ja", "ru"); // na ordem das colunas
    private static volatile Map<String, String> texts = new HashMap<>();
    private static String now = "pt";

    /** Chamar antes de montar cada tela: a pessoa pode ter trocado a lingua do celular. Sem nenhuma da lista, ingles. */
    static void start(Context c) {
        LocaleList wanted = c.getResources().getConfiguration().getLocales();
        String code = "en";
        for (int i = wanted.size() - 1; i >= 0; i--) if (ALL.contains(wanted.get(i).getLanguage())) code = wanted.get(i).getLanguage();
        if (code.equals(now)) return;
        Map<String, String> read = new HashMap<>();
        int column = ALL.indexOf(code);
        if (column > 0) try (BufferedReader in = new BufferedReader(new InputStreamReader(c.getAssets().open("textos.txt"), StandardCharsets.UTF_8))) {
            for (String line; (line = in.readLine()) != null;) {
                if (line.isEmpty() || line.charAt(0) == '#') continue;
                String[] cells = line.split(" \\| ");
                read.put(cells[0], cells[column]);
            }
        } catch (IOException e) { return; }
        texts = read;
        now = code;
    }

    static String tr(String text, Object... values) {
        String s = texts.getOrDefault(text, text);
        if (values.length == 0) return s;
        StringBuilder out = new StringBuilder();
        for (int i = 0; i < s.length(); i++) {
            // Troca em uma passada so: um nome com "{1}" dentro nao vira outra coisa.
            int n = s.charAt(i) == '{' && i + 2 < s.length() && s.charAt(i + 2) == '}' ? s.charAt(i + 1) - '0' : -1;
            if (n >= 0 && n < values.length) { out.append(values[n]); i += 2; } else out.append(s.charAt(i));
        }
        return out.toString();
    }
}
