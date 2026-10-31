const fs=require('fs'),path=require('path'),Module=require('module');
let wrapper=fs.readFileSync(path.join(__dirname,'build_revision03.cjs'),'utf8');
wrapper=wrapper.replace("const variant=process.argv[2];", "const variant='A';");
wrapper=wrapper.replace("'Revision03'+variant", "'Revision04'");
wrapper=wrapper.replace("'А · цветущая опушка'", "'04 · крупные формы, спокойный фон'");
wrapper=wrapper.replace("let wrapper=", "let wrapper=");
wrapper=wrapper.replace("const m=new Module", "wrapper=wrapper.replace('asset.h*0.58','asset.h*0.61').replace('source y=58%', 'source y=61%');\nconst m=new Module");
const m=new Module(path.join(__dirname,'rev04_wrapper.cjs'),module);m.filename=path.join(__dirname,'rev04_wrapper.cjs');m.paths=module.paths;m._compile(wrapper,m.filename);
