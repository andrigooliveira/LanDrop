package lat.andrigo.landrop;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.HttpURLConnection;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.net.Socket;
import java.net.SocketTimeoutException;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.SecureRandom;
import java.util.Arrays;
import java.util.Collections;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * Procura PCs com o LanDrop na rede. Pergunta para todos de uma vez e, como ha firewall que barra essa pergunta, tambem
 * bate na porta de cada vizinho. O que vem daqui e so um palpite: quem prova ser o PC certo e o Wire ou o Meet.
 * So Java comum. O outro lado e /quem, em Server.cs, e o Beacon.cs.
 */
final class Finder {
    static final int PORT = 47800;
    private static final byte[] ASK = "LANDROP*".getBytes(StandardCharsets.US_ASCII);

    /** name e null se o PC esta escondido da busca. */
    static final class Found {
        final String place, print, kind, name;
        final int secure;
        Found(String place, int secure, String print, String kind, String name) { this.place = place; this.secure = secure; this.print = print; this.kind = kind; this.name = name; }
    }

    /** Chamado de varias threads, uma vez por PC. true: pode parar. */
    interface Seen { boolean at(Found f); }

    static void search(int port, Seen seen) throws IOException {
        Set<String> tried = ConcurrentHashMap.newKeySet();
        AtomicBoolean stop = new AtomicBoolean();
        ExecutorService pool = Executors.newFixedThreadPool(64);
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                if (!n.isUp() || n.isLoopback()) continue;
                for (InterfaceAddress a : n.getInterfaceAddresses()) {
                    if (!(a.getAddress() instanceof Inet4Address) || a.getBroadcast() == null || !a.getAddress().isSiteLocalAddress()) continue;
                    InetAddress all = a.getBroadcast();
                    pool.execute(() -> shout(all, port, host -> pool.execute(() -> knock(host, port, tried, stop, seen))));
                    byte[] own = a.getAddress().getAddress();
                    for (int i = 1; i < 255; i++) {
                        if (i == (own[3] & 255)) continue;
                        String host = (own[0] & 255) + "." + (own[1] & 255) + "." + (own[2] & 255) + "." + i;
                        pool.execute(() -> knock(host, port, tried, stop, seen));
                    }
                }
            }
            // O que chega pela pergunta geral pode entrar depois: espera a fila esvaziar com tudo ja respondido.
            long end = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            java.util.concurrent.ThreadPoolExecutor busy = (java.util.concurrent.ThreadPoolExecutor) pool;
            while (!stop.get() && System.nanoTime() < end && (busy.getActiveCount() > 0 || !busy.getQueue().isEmpty())) Thread.sleep(40);
        } catch (InterruptedException e) { Thread.currentThread().interrupt(); }
        finally {
            stop.set(true);
            pool.shutdownNow();
        }
    }

    private static void knock(String host, int port, Set<String> tried, AtomicBoolean stop, Seen seen) {
        if (stop.get() || !tried.add(host)) return;
        try (Socket s = new Socket()) { s.connect(new InetSocketAddress(host, port), 700); }
        catch (IOException e) { tried.remove(host); return; } // a pergunta geral ainda pode acha-lo
        try {
            Found f = who(host + ":" + port);
            if (!stop.get() && seen.at(f)) stop.set(true);
        } catch (IOException ignored) { } // outra coisa nessa porta
    }

    /** Pergunta a um endereco se ha um LanDrop ali. */
    static Found who(String place) throws IOException {
        HttpURLConnection c = (HttpURLConnection) new URL("http://" + place + "/quem").openConnection();
        c.setConnectTimeout(1500);
        c.setReadTimeout(2000);
        c.setInstanceFollowRedirects(false);
        try {
            int code = c.getResponseCode();
            if (code == 404) { // PC com a versao 0.2: nao diz o nome, mas pode ser o que ja conhecemos
                return new Found(place, 0, "", "", null);
            }
            if (code != 200) throw new IOException("nao e o LanDrop");
            String[] said = text(c.getInputStream(), 512).split("\n", 5);
            if (!said[0].equals("LanDrop")) throw new IOException("nao e o LanDrop");
            if (said.length < 5 || !said[1].matches("\\d{4,5}") || !said[2].matches("[0-9a-f]{16}")) return new Found(place, 0, "", "", null);
            return new Found(place, Integer.parseInt(said[1]), said[2], said[3], clean(said[4]));
        } finally { c.disconnect(); }
    }

    static String text(InputStream in, int most) throws IOException {
        ByteArrayOutputStream all = new ByteArrayOutputStream();
        byte[] b = new byte[512];
        try (InputStream from = in) { for (int n; all.size() < most && (n = from.read(b, 0, Math.min(b.length, most - all.size()))) > 0; ) all.write(b, 0, n); }
        return new String(all.toByteArray(), StandardCharsets.UTF_8);
    }

    /** O nome vem da rede e aparece na tela: sem quebras nem letras invisiveis, e curto. */
    static String clean(String name) {
        String s = name.replaceAll("[\\p{Cc}\\p{Cf}\\p{Zl}\\p{Zp}]", "").trim();
        if (s.length() > 40) s = s.substring(0, 40);
        return s.isEmpty() ? "PC" : s;
    }

    private interface Host { void at(String host); }

    /** Pergunta para a rede toda. Alcanca tambem as redes maiores que 254 enderecos. */
    private static void shout(InetAddress everyone, int port, Host found) {
        byte[] ask = Arrays.copyOf(ASK, ASK.length + 16), draw = new byte[16];
        new SecureRandom().nextBytes(draw);
        System.arraycopy(draw, 0, ask, ASK.length, 16);
        try (DatagramSocket s = new DatagramSocket()) {
            s.setBroadcast(true);
            for (int turn = 0; turn < 3; turn++) { // um pacote desses pode se perder
                s.send(new DatagramPacket(ask, ask.length, everyone, port));
                long end = System.nanoTime() + 500_000_000L;
                for (long left; (left = (end - System.nanoTime()) / 1_000_000) > 0; ) {
                    DatagramPacket got = new DatagramPacket(new byte[64], 64);
                    s.setSoTimeout((int) left);
                    try { s.receive(got); } catch (SocketTimeoutException e) { break; }
                    if (Arrays.equals(Arrays.copyOf(got.getData(), got.getLength()), ask)) found.at(got.getAddress().getHostAddress());
                }
            }
        } catch (IOException | java.util.concurrent.RejectedExecutionException ignored) { } // rede sem saida, ou a busca ja acabou
    }
}
