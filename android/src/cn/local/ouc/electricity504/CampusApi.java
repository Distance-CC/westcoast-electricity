package cn.local.ouc.electricity504;

import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.net.Proxy;
import java.io.*;
import java.nio.charset.StandardCharsets;

public final class CampusApi implements AutoCloseable {
    public interface ConnectionFactory { HttpURLConnection open(URL url) throws IOException; }
    private final ConnectionFactory connections;
    public CampusApi(){this(url -> (HttpURLConnection)url.openConnection(Proxy.NO_PROXY));}
    public CampusApi(ConnectionFactory connections){this.connections=connections;}
    public static final String[] NAMES = {"照明与插座", "空调"};
    private volatile boolean closed;
    private volatile HttpURLConnection active;
    public String request(Dormitory dorm,int index) throws Exception {
        if(!dorm.has(index))throw new IOException("未选择此电表");
        return post("/feemanager/findSurplusElectricByMeterSearchPower.action","equipmentInfoId="+URLEncoder.encode(dorm.ids[index],"UTF-8"));
    }
    public String post(String path,String form) throws Exception {
        if(closed) throw new IOException("Query cancelled");
        HttpURLConnection c=connections.open(new URL("http://10.128.13.25"+path));
        active=c;
        try {
            if(closed) throw new IOException("Query cancelled");
            c.setConnectTimeout(12000);c.setReadTimeout(20000);c.setInstanceFollowRedirects(false);
            c.setRequestMethod("POST");c.setDoOutput(true);
            c.setRequestProperty("Content-Type","application/x-www-form-urlencoded; charset=UTF-8");c.setRequestProperty("Accept","application/json");
            byte[] payload=form.getBytes(StandardCharsets.UTF_8);
            c.setFixedLengthStreamingMode(payload.length);
            try(OutputStream out=c.getOutputStream()){out.write(payload);}
            if(c.getResponseCode()!=200)throw new IOException("HTTP "+c.getResponseCode());
            try(InputStream in=c.getInputStream();ByteArrayOutputStream out=new ByteArrayOutputStream()) {
                byte[] buffer=new byte[4096];int n;
                while((n=in.read(buffer))!=-1){if(closed)throw new IOException("Query cancelled");if(out.size()+n>(path.startsWith("/feemanager/")?262144:2097152))throw new IOException("Response too large");out.write(buffer,0,n);}
                return new String(out.toByteArray(),StandardCharsets.UTF_8);
            }
        } finally {c.disconnect();active=null;}
    }
    @Override public void close(){closed=true;HttpURLConnection c=active;if(c!=null)c.disconnect();}
}
