import org.nextdroid.setup.Installer;
import java.io.*;
import java.nio.file.*;
public class ZipTest {
 public static void main(String[] args)throws Exception{
   File root=Files.createTempDirectory(Paths.get("."),"test").toFile();
   Installer i=new Installer(root,new FileInputStream(args[0]));
   File save=new File(root,"save");
   save.createNewFile();
   i.install(new FileInputStream(args[1]),p->{});
   if(!i.ready())throw new AssertionError();
   try{ i.install(new ByteArrayInputStream(new byte[8]),p->{});throw new AssertionError(); }
   catch(IOException expected){}
   if(!save.exists()||!i.ready())throw new AssertionError();
   System.out.println("ZIP OK "+root);
 }
}
