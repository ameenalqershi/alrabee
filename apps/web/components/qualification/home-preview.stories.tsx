import type { Meta, StoryObj } from '@storybook/react-vite';
import { HomePreview } from './home-preview';
const meta={title:'Qualification/WEB-01',component:HomePreview,parameters:{layout:'fullscreen'}} satisfies Meta<typeof HomePreview>;
export default meta;
export const FigmaFixture:StoryObj<typeof meta>={};
