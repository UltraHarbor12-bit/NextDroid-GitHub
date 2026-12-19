package org.nextdroid.setup;

import java.io.*;
import java.nio.file.*;
import java.security.*;
import java.util.*;
import java.util.zip.*;

public final class Installer {
    public interface Progress { void update(int percent); }
    private final File root;
    private final Map<String,String[]> expected = new LinkedHashMap<>();
    private final String[] folders={"reAddcont","rePatch"};
    private long total;
    public Installer(File root, InputStream manifest) throws IOException {
        this.root=root;
        try(BufferedReader r=new BufferedReader(new InputStreamReader(manifest,"UTF-8"))){
            String row;
            while((row=r.readLine())!=null){
                String[] a=row.split("\\t");
                if(a.length!=3 || !a[0].matches("(rePatch|reAddcont)/PCSH00261/[a-zA-Z0-9_./]+") || a[0].contains(".."))
                    throw new IOException("Invalid index");
                expected.put(a[0],a);
                total+=Long.parseLong(a[1]);
            }
        }
        if(expected.size()!=46)throw new IOException("Incomplete index");
    }
    private static File file(File base,String name){
        return new File(base,name.replace("/PCSH00261/","/"));
    }
    public boolean ready(){
        for(String[] a:expected.values()){
            File f=file(root,a[0]);
            if(!f.isFile() || f.length()!=Long.parseLong(a[1]))return false;
        }
        return true;
    }
    public boolean media(){
        File base=new File(root,"app/Media/StreamingAssets");
        return new File(base,"Movies/movie00.mp4").isFile() && new File(base,"Audio/BGM/BGM04_01.ogg").isFile();
    }
    private static void clean(File f)throws IOException {
        if(!Files.isSymbolicLink(f.toPath()) && f.isDirectory()){
            File[] list=f.listFiles();
            if(list==null)throw new IOException("Cannot read the temporary folder");
            for(File child:list)clean(child);
        }
        Files.deleteIfExists(f.toPath());
    }
    private static void move(File src,File dest)throws IOException{
        if(!src.renameTo(dest))throw new IOException("Could not move "+src.getName());
    }
    // Only these two data folders can be replaced. Never touch saves or media.
    public void recover()throws IOException{
        File stage=new File(root,".nd-stage");
        File old=new File(root,".nd-old");
        if(old.isDirectory() && !new File(old,"done").exists()){
            for(String folder:folders){
                File target=new File(root,folder), backup=new File(old,folder);
                if(backup.exists()){
                    clean(target);
                    move(backup,target);
                }else if(new File(old,folder+".absent").exists())clean(target);
            }
        }
        clean(old); clean(stage);
    }
    public void install(InputStream input,Progress progress)throws Exception{
        recover();
        if(root.getUsableSpace()<total+128L*1024*1024)throw new IOException("Free at least 2.7 GB for installation.");
        File stage=new File(root,".nd-stage"), old=new File(root,".nd-old");
        Set<String> seen=new HashSet<>();
        long written=0, expanded=0;
        byte[] buf=new byte[256*1024];
        int count=0,last=-1;
        try{
            try(ZipInputStream zip=new ZipInputStream(new BufferedInputStream(input,1024*1024))){
                ZipEntry entry;
                while((entry=zip.getNextEntry())!=null){
                    if(++count>1024)throw new IOException("Too many entries");
                    String key=entry.getName();
                    String[] spec=expected.get(key);
                    if(spec!=null && !seen.add(key))throw new IOException("Duplicate entry");
                    File out=spec==null?null:file(stage,key);
                    if(out!=null)Files.createDirectories(out.getParentFile().toPath());
                    long size=0,limit=spec==null?1100000000L:Long.parseLong(spec[1]);
                    MessageDigest sha=MessageDigest.getInstance("SHA-256");
                    try(OutputStream sink=out==null?null:new BufferedOutputStream(new FileOutputStream(out))){
                        int n;
                        while((n=zip.read(buf))!=-1){
                            if(Thread.currentThread().isInterrupted())throw new InterruptedIOException("Cancelled");
                            size+=n; expanded+=n;
                            if(size>limit || expanded>4000000000L)throw new IOException("Unsupported size");
                            if(sink==null)continue;
                            sink.write(buf,0,n);sha.update(buf,0,n);
                            written+=n;
                            int percent=(int)(99*written/total);
                            if(percent!=last){last=percent;progress.update(percent);}
                        }
                    }
                    if(spec!=null && (size!=limit || !String.format(Locale.ROOT,"%064x",new java.math.BigInteger(1,sha.digest())).equals(spec[2])))
                        throw new IOException("File does not match the supported edition • "+key);
                }
            }
            if(seen.size()!=expected.size())throw new IOException("Incomplete ZIP or wrong edition. Missing "+(expected.size()-seen.size())+" files.");
            Files.createDirectory(old.toPath());
            for(String folder:folders){
                File target=new File(root,folder);
                if(target.exists())move(target,new File(old,folder));
                else Files.createFile(new File(old,folder+".absent").toPath());
                move(new File(stage,folder),target);
            }
            if(!ready())throw new IOException("Installation incomplete");
            Files.createFile(new File(old,"done").toPath());
            progress.update(100);
        }finally{recover();}
    }
}
