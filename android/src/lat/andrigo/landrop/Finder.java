package lat.andrigo.landrop;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.net.SocketTimeoutException;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;

/**
 * Acha o PC quando o endereco dele muda: pergunta para a rede e so aceita a resposta de quem prova conhecer a chave
 * do QR code. A chave nao viaja. O outro lado e o Beacon.cs. So Java comum, para dar para testar fora do Android.
 */
final class Finder {
    private static final byte[] ASK = "LANDROP?".getBytes(StandardCharsets.US_ASCII), REPLY = "LANDROP!".getBytes(StandardCharsets.US_ASCII);
    private static final int NONCE = 16, PLACE = 6, PROOF = 32;

    /** O endereco "ip:porta", ou null se ninguem com a chave respondeu. */
    static String find(String key, List<InetAddress> where, int port) throws IOException {
        byte[] nonce = new byte[NONCE];
        new SecureRandom().nextBytes(nonce);
        byte[] ask = join(ASK, nonce);
        try (DatagramSocket s = new DatagramSocket()) {
            s.setBroadcast(true);
            for (int turn = 0; turn < 3; turn++) { // um pacote desses pode se perder
                for (InetAddress a : where) {
                    try { s.send(new DatagramPacket(ask, ask.length, a, port)); } catch (IOException ignored) { } // rede sem saida
                }
                long end = System.nanoTime() + 700_000_000L;
                for (long left; (left = (end - System.nanoTime()) / 1_000_000) > 0; ) {
                    DatagramPacket got = new DatagramPacket(new byte[128], 128);
                    s.setSoTimeout((int) left);
                    try { s.receive(got); } catch (SocketTimeoutException e) { break; }
                    String place = read(key, nonce, Arrays.copyOf(got.getData(), got.getLength()));
                    if (place != null) return place;
                }
            }
        }
        return null;
    }

    static String read(String key, byte[] nonce, byte[] b) throws IOException {
        if (b.length != REPLY.length + PLACE + PROOF || !Arrays.equals(Arrays.copyOf(b, REPLY.length), REPLY)) return null;
        byte[] place = Arrays.copyOfRange(b, REPLY.length, REPLY.length + PLACE), proof = Arrays.copyOfRange(b, REPLY.length + PLACE, b.length);
        try {
            Mac mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(key.getBytes(StandardCharsets.UTF_8), "HmacSHA256"));
            byte[] wanted = mac.doFinal(join("landrop-achar".getBytes(StandardCharsets.US_ASCII), nonce, place));
            if (!MessageDigest.isEqual(wanted, proof)) return null;
        } catch (GeneralSecurityException e) { throw new IOException(e); }
        return (place[0] & 255) + "." + (place[1] & 255) + "." + (place[2] & 255) + "." + (place[3] & 255) + ":" + ((place[4] & 255) << 8 | place[5] & 255);
    }

    /** O endereco "para todos" de cada rede em que o celular esta. */
    static List<InetAddress> everywhere() throws IOException {
        List<InetAddress> all = new ArrayList<>();
        for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
            if (!n.isUp() || n.isLoopback()) continue;
            for (InterfaceAddress a : n.getInterfaceAddresses())
                if (a.getAddress() instanceof Inet4Address && a.getBroadcast() != null) all.add(a.getBroadcast());
        }
        return all;
    }

    private static byte[] join(byte[]... parts) {
        ByteArrayOutputStream all = new ByteArrayOutputStream();
        for (byte[] p : parts) all.write(p, 0, p.length);
        return all.toByteArray();
    }
}
