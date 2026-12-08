import '../app/globals.css';
import type { Preview } from '@storybook/react-vite';
const preview: Preview={parameters:{layout:'centered'},decorators:[(Story)=>{if(typeof document!=='undefined'){document.documentElement.lang='ar';document.documentElement.dir='rtl';}return Story();}]};
export default preview;
